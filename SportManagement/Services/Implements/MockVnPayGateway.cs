using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using Microsoft.Extensions.Options;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class MockVnPayGateway : IPaymentGateway
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private const string VnPayDateFormat = "yyyyMMddHHmmss";
    private readonly VnPayOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MockVnPayGateway> _logger;
    private readonly InMemoryGatewayTransactionStore _store;
    private readonly ConcurrentDictionary<Guid, GatewayRefundResult> _scriptedRefundResults = new();

    public MockVnPayGateway(IOptions<VnPayOptions> options, IHttpClientFactory httpClientFactory, ILogger<MockVnPayGateway> logger, InMemoryGatewayTransactionStore store)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _store = store;
    }

    private DateTime UtcNow => DateTime.UtcNow;

    public Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (request.PaymentId == Guid.Empty)
            throw new ArgumentException("Payment ID must not be empty.", nameof(request));
        ValidateWholeVndAmount(request.Amount, nameof(request.Amount), "Payment amount");
        if (string.IsNullOrWhiteSpace(request.OrderInfo))
            throw new ArgumentException("Order information is required", nameof(request));
        if (!IPAddress.TryParse(request.ClientIp, out _))
            throw new ArgumentException("Client IP must be a valid IPv4 or IPv6 address", nameof(request));
        var createdAtUtc = NormalizeUtcTimestamp(request.CreatedAtUtc, nameof(request.CreatedAtUtc));
        var expiresAtUtc = NormalizeUtcTimestamp(request.ExpiresAtUtc, nameof(request.ExpiresAtUtc));
        if (expiresAtUtc <= createdAtUtc)
            throw new ArgumentException("Payment expiry must be later than payment creation", nameof(request));
        var normalizedRequest = new GatewayPaymentRequest
        {
            PaymentId = request.PaymentId,
            Amount = request.Amount,
            OrderInfo = request.OrderInfo,
            ClientIp = request.ClientIp,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        };
        var merchantReference = request.PaymentId.ToString("N");
        var parameters = BuildPaymentParameters(normalizedRequest, merchantReference);
        var paymentUrl = BuildUrl(_options.PayUrl, VnPaySignature.BuildSignedQueryString(parameters, _options.HashSecret));
        var result = new GatewayPaymentResult
        {
            MerchantReference = merchantReference,
            PaymentUrl = paymentUrl,
            ExpiresAtUtc = expiresAtUtc
        };
        var stored = _store.GetOrAddPayment(request.PaymentId, normalizedRequest, () => new StoredGatewayTransaction { Request = normalizedRequest, PaymentResult = result });
        return Task.FromResult(stored.PaymentResult);
    }

    public Task<GatewayCallbackResult> VerifyCallbackAsync(IReadOnlyDictionary<string, string> parameters)
    {
        _options.Validate();
        if (!VnPaySignature.VerifyCallbackSignature(parameters, _options.HashSecret))
            return Task.FromResult(new GatewayCallbackResult { IsSignatureValid = false });
        if (!string.Equals(GetParameter(parameters, "vnp_TmnCode"), _options.TmnCode, StringComparison.Ordinal))
            return Task.FromResult(new GatewayCallbackResult { IsSignatureValid = false });
        var result = new GatewayCallbackResult
        {
            IsSignatureValid = true,
            MerchantReference = GetParameter(parameters, "vnp_TxnRef"),
            ResponseCode = GetParameter(parameters, "vnp_ResponseCode"),
            BankCode = GetParameter(parameters, "vnp_BankCode"),
            GatewayTransactionNo = GetParameter(parameters, "vnp_TransactionNo"),
            IsSuccess = GetParameter(parameters, "vnp_ResponseCode") == "00" && GetParameter(parameters, "vnp_TransactionStatus") == "00"
        };
        var amountText = GetParameter(parameters, "vnp_Amount");
        if (long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amountX100))
            result.Amount = amountX100 / 100m;
        var payDate = GetParameter(parameters, "vnp_PayDate");
        if (TryParseVnPayDate(payDate, out var paidAtUtc))
            result.PaidAtUtc = paidAtUtc;
        return Task.FromResult(result);
    }

    public Task<GatewayTransactionResult> QueryAsync(GatewayQueryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (string.IsNullOrWhiteSpace(request.MerchantReference))
            throw new ArgumentException("Merchant reference is required", nameof(request));
        var transactionDateUtc = NormalizeUtcTimestamp(request.TransactionDateUtc, nameof(request.TransactionDateUtc));
        if (!_store.TryGetTransaction(request.MerchantReference, out var transaction))
        {
            return Task.FromResult(new GatewayTransactionResult { Status = GatewayTransactionStatus.NotFound });
        }
        if (transaction!.Request.CreatedAtUtc != transactionDateUtc)
            return Task.FromResult(new GatewayTransactionResult { Status = GatewayTransactionStatus.NotFound });
        lock (transaction.SyncRoot)
        {
            if (transaction.Status == GatewayTransactionStatus.Pending && DateTime.UtcNow > transaction.Request.ExpiresAtUtc)
                return Task.FromResult(new GatewayTransactionResult { Status = GatewayTransactionStatus.NotFound });
            return Task.FromResult(new GatewayTransactionResult
            {
                Status = transaction.Status,
                Amount = transaction.Request.Amount,
                GatewayTransactionNo = transaction.GatewayTransactionNo,
                ResponseCode = transaction.ResponseCode,
                PaidAtUtc = transaction.PaidAtUtc
            });
        }
    }

    public Task<GatewayRefundResult> QueryRefundAsync(GatewayRefundQueryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (request.RefundId == Guid.Empty)
            throw new ArgumentException("Refund ID must not be empty", nameof(request));
        if (string.IsNullOrWhiteSpace(request.MerchantReference))
            throw new ArgumentException("Merchant reference is required", nameof(request));
        var transactionDateUtc = NormalizeUtcTimestamp(request.TransactionDateUtc, nameof(request.TransactionDateUtc));
        var refundLock = _store.GetRefundLock(request.RefundId);
        lock (refundLock)
        {
            if (!_store.TryGetRefund(request.RefundId, out var storedRefund))
            {
                return Task.FromResult(new GatewayRefundResult
                {
                    Status = GatewayRefundStatus.NotFound,
                    ResponseCode = "91",
                    Message = "Refund not found; submitting this RefundId is safe"
                });
            }
            if (!string.Equals(storedRefund!.MerchantReference, request.MerchantReference, StringComparison.Ordinal) || storedRefund.TransactionDateUtc != transactionDateUtc)
            {
                throw new ArgumentException("Refund query does not match the stored refund identity", nameof(request));
            }
            return Task.FromResult(InMemoryGatewayTransactionStore.CopyRefundResult(storedRefund.Result));
        }
    }

    public Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (request.RefundId == Guid.Empty)
            throw new ArgumentException("Refund id must not be empty", nameof(request));
        ValidateWholeVndAmount(request.Amount, nameof(request.Amount), "Refund amount");
        if (string.IsNullOrWhiteSpace(request.MerchantReference) || string.IsNullOrWhiteSpace(request.GatewayTransactionNo))
            throw new ArgumentException("Merchant and gateway transaction references are required", nameof(request));
        if (string.IsNullOrWhiteSpace(request.RequestedBy))
            throw new InvalidOperationException("Refund requester is required");
        var transactionDateUtc = NormalizeUtcTimestamp(request.TransactionDateUtc, nameof(request.TransactionDateUtc));
        var normalizedRequest = new GatewayRefundRequest
        {
            RefundId = request.RefundId,
            MerchantReference = request.MerchantReference,
            GatewayTransactionNo = request.GatewayTransactionNo,
            TransactionDateUtc = transactionDateUtc,
            Amount = request.Amount,
            IsFullRefund = request.IsFullRefund,
            Reason = request.Reason,
            RequestedBy = request.RequestedBy
        };
        var refundLock = _store.GetRefundLock(request.RefundId);
        lock (refundLock)
        {
            if (_store.TryGetRefund(request.RefundId, out var previousRefund))
            {
                if (!string.Equals(previousRefund!.MerchantReference, request.MerchantReference, StringComparison.Ordinal) || previousRefund.Amount != request.Amount || previousRefund.IsFullRefund != request.IsFullRefund || !string.Equals(previousRefund.GatewayTransactionNo, normalizedRequest.GatewayTransactionNo, StringComparison.Ordinal) || previousRefund.TransactionDateUtc != normalizedRequest.TransactionDateUtc)
                {
                    return Task.FromResult(new GatewayRefundResult
                    {
                        Status = GatewayRefundStatus.Failed,
                        ResponseCode = "94",
                        Message = "RefundId was already used with different parameters",
                        GatewayTransactionNo = previousRefund.Result.GatewayTransactionNo
                    });
                }
                return Task.FromResult(InMemoryGatewayTransactionStore.CopyRefundResult(previousRefund.Result));
            }

            if (!_store.TryGetTransaction(normalizedRequest.MerchantReference, out var transaction))
            {
                return Task.FromResult(StoreRefundResult(normalizedRequest, new GatewayRefundResult
                {
                    Status = GatewayRefundStatus.Failed,
                    ResponseCode = "91",
                    Message = "Original transaction not found"
                }));
            }

            lock (transaction!.SyncRoot)
            {
                if (transaction.Status != GatewayTransactionStatus.Succeeded || transaction.GatewayTransactionNo != normalizedRequest.GatewayTransactionNo || transaction.Request.CreatedAtUtc != transactionDateUtc)
                {
                    return Task.FromResult(StoreRefundResult(normalizedRequest, new GatewayRefundResult
                    {
                        Status = GatewayRefundStatus.Failed,
                        ResponseCode = "91",
                        Message = "Successful original transaction not found"
                    }));
                }
                var refundableAmount = transaction.Request.Amount - transaction.RefundedAmount;
                if (request.Amount > refundableAmount || (request.IsFullRefund && request.Amount != refundableAmount))
                {
                    return Task.FromResult(StoreRefundResult(normalizedRequest, new GatewayRefundResult
                    {
                        Status = GatewayRefundStatus.Failed,
                        ResponseCode = "93",
                        Message = "Refund amount exceeds the refundable balance.",
                        GatewayTransactionNo = transaction.GatewayTransactionNo
                    }));
                }
                if (_scriptedRefundResults.TryRemove(request.RefundId, out var scriptedResult))
                {
                    if (scriptedResult.Status is GatewayRefundStatus.Succeeded or GatewayRefundStatus.Pending)
                        transaction.RefundedAmount += request.Amount;
                    var scriptedResultCopy = InMemoryGatewayTransactionStore.CopyRefundResult(scriptedResult);
                    scriptedResultCopy.GatewayTransactionNo = transaction.GatewayTransactionNo!;
                    return Task.FromResult(StoreRefundResult(normalizedRequest, scriptedResultCopy));
                }
                var result = new GatewayRefundResult
                {
                    Status = GatewayRefundStatus.Succeeded,
                    ResponseCode = "00",
                    Message = "Refund completed successfully.",
                    ProcessedAtUtc = UtcNow,
                    GatewayTransactionNo = transaction.GatewayTransactionNo!
                };
                transaction.RefundedAmount += request.Amount;
                return Task.FromResult(StoreRefundResult(normalizedRequest, result));
            }
        }
    }

    public void ScriptRefundResult(Guid refundId, GatewayRefundResult result)
    {
        if (refundId == Guid.Empty)
            throw new ArgumentException("Refund ID must not be empty", nameof(refundId));
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status == GatewayRefundStatus.NotFound)
            throw new ArgumentException("NotFound is reserved for QueryRefundAsync when the RefundId has never been seen", nameof(result));
        _scriptedRefundResults[refundId] = result;
    }

    public void ResolvePendingRefund(Guid refundId, GatewayRefundStatus outcome)
    {
        if (refundId == Guid.Empty)
            throw new ArgumentException("Refund id must not be empty", nameof(refundId));
        if (outcome is not (GatewayRefundStatus.Succeeded or GatewayRefundStatus.Failed))
            throw new ArgumentException("Pending refund can only resolve to succeeded or failed", nameof(outcome));
        var refundLock = _store.GetRefundLock(refundId);
        lock (refundLock)
        {
            if (!_store.TryGetRefund(refundId, out var storedRefund) ||
                storedRefund!.Result.Status != GatewayRefundStatus.Pending)
            {
                throw new InvalidOperationException("Refund is not pending");
            }
            if (!_store.TryGetTransaction(storedRefund.MerchantReference, out var transaction))
                throw new InvalidOperationException("Original mock transaction was not found");
            lock (transaction!.SyncRoot)
            {
                if (storedRefund.Result.Status != GatewayRefundStatus.Pending)
                    throw new InvalidOperationException("Refund is not pending");
                if (outcome == GatewayRefundStatus.Failed)
                    transaction.RefundedAmount -= storedRefund.Amount;
                storedRefund.Result = new GatewayRefundResult
                {
                    Status = outcome,
                    ResponseCode = outcome == GatewayRefundStatus.Succeeded ? "00" : string.Empty,
                    Message = outcome == GatewayRefundStatus.Succeeded ? "Refund completed successfully." : "Scripted refund failure was confirmed.",
                    ProcessedAtUtc = UtcNow,
                    GatewayTransactionNo = transaction.GatewayTransactionNo ?? string.Empty
                };
            }
        }
    }

    public MockPaymentPageInfo GetMockPaymentPageInfo(IReadOnlyDictionary<string, string> parameters)
    {
        _options.Validate();
        if (!VnPaySignature.VerifyPaymentLinkSignature(parameters, _options.HashSecret))
            return InvalidPage("Payment link has an invalid signature and cannot be used");
        var merchantReference = GetParameter(parameters, "vnp_TxnRef");
        if (string.IsNullOrWhiteSpace(merchantReference) || !_store.TryGetTransaction(merchantReference, out var transaction))
            return InvalidPage("This payment link does not identify a stored mock transaction.");
        var amountText = GetParameter(parameters, "vnp_Amount");
        var expireDateText = GetParameter(parameters, "vnp_ExpireDate");
        var expectedAmountX100 = (long)(transaction!.Request.Amount * 100m);
        if (!long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amountX100) || amountX100 != expectedAmountX100 || GetParameter(parameters, "vnp_TmnCode") != _options.TmnCode || GetParameter(parameters, "vnp_OrderInfo") != transaction.Request.OrderInfo || !TryParseVnPayDate(expireDateText, out var expiresAtUtc) || !string.Equals(expireDateText, ToVnPayDate(transaction.Request.ExpiresAtUtc), StringComparison.Ordinal))
        {
            return InvalidPage("Payment link values do not match the stored mock transaction");
        }
        return new MockPaymentPageInfo
        {
            IsValid = true,
            Message = expiresAtUtc <= UtcNow ? "Payment has expired; no action can be taken" : string.Empty,
            IsExpired = expiresAtUtc <= UtcNow,
            OrderInfo = transaction.Request.OrderInfo,
            Amount = transaction.Request.Amount,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    private static void ValidateWholeVndAmount(decimal amount, string parameterName, string displayName)
    {
        if (amount <= 0 || decimal.Truncate(amount) != amount || amount > long.MaxValue / 100m)
            throw new ArgumentException($"{displayName} must be a positive whole-VND value within VNPay's supported range", parameterName);
    }

    public async Task<string> CompleteMockPaymentAsync(IReadOnlyDictionary<string, string> parameters, string responseCode)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _options.Validate();
        if (responseCode is not ("00" or "24" or "51" or "11" or "99"))
            throw new ArgumentException("Unsupported mock payment result code", nameof(responseCode));
        var pageInfo = GetMockPaymentPageInfo(parameters);
        if (!pageInfo.IsValid)
            throw new InvalidOperationException(pageInfo.Message);
        if (pageInfo.IsExpired)
            throw new InvalidOperationException("Payment has expired and cannot be completed");
        var merchantReference = GetParameter(parameters, "vnp_TxnRef");
        if (string.IsNullOrWhiteSpace(merchantReference)
            || !_store.TryGetTransaction(merchantReference, out var transaction))
            throw new InvalidOperationException("Mock transaction was not found");
        IReadOnlyDictionary<string, string> finalParameters;
        lock (transaction!.SyncRoot)
        {
            if (transaction.FinalCallbackParameters != null)
            {
                finalParameters = transaction.FinalCallbackParameters;
            }
            else
            {
                var isSuccess = responseCode == "00";
                var gatewayTransactionNo = Guid.NewGuid().ToString("N");
                var paidAtUtc = isSuccess ? UtcNow : (DateTime?)null;
                var resultParameters = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["vnp_TmnCode"] = _options.TmnCode,
                    ["vnp_Amount"] = parameters["vnp_Amount"],
                    ["vnp_BankCode"] = isSuccess ? "MOCKBANK" : string.Empty,
                    ["vnp_BankTranNo"] = isSuccess ? gatewayTransactionNo : string.Empty,
                    ["vnp_CardType"] = isSuccess ? "ATM" : string.Empty,
                    ["vnp_OrderInfo"] = parameters["vnp_OrderInfo"],
                    ["vnp_PayDate"] = isSuccess ? ToVnPayDate(paidAtUtc!.Value) : string.Empty,
                    ["vnp_ResponseCode"] = responseCode,
                    ["vnp_TransactionNo"] = gatewayTransactionNo,
                    ["vnp_TransactionStatus"] = isSuccess ? "00" : "02",
                    ["vnp_TxnRef"] = merchantReference
                };
                resultParameters["vnp_SecureHash"] = VnPaySignature.CreateSignature(resultParameters, _options.HashSecret);
                if (_options.ForceBadSignature)
                    resultParameters["vnp_SecureHash"] = new string('0', 128);
                transaction.Status = isSuccess ? GatewayTransactionStatus.Succeeded : GatewayTransactionStatus.Failed;
                transaction.GatewayTransactionNo = gatewayTransactionNo;
                transaction.ResponseCode = responseCode;
                transaction.PaidAtUtc = paidAtUtc;
                transaction.FinalCallbackParameters = resultParameters;
                finalParameters = resultParameters;
            }
        }
        await SendIpnAsync(finalParameters);
        return BuildUrl(_options.ReturnUrl, VnPaySignature.BuildQueryString(finalParameters));
    }

    private Dictionary<string, string> BuildPaymentParameters(GatewayPaymentRequest request, string merchantReference)
    {
        var amountX100 = checked((long)(request.Amount * 100m));
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = _options.TmnCode,
            ["vnp_Amount"] = amountX100.ToString(CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = merchantReference,
            ["vnp_OrderInfo"] = request.OrderInfo,
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = _options.ReturnUrl,
            ["vnp_IpAddr"] = request.ClientIp,
            ["vnp_CreateDate"] = ToVnPayDate(request.CreatedAtUtc),
            ["vnp_ExpireDate"] = ToVnPayDate(request.ExpiresAtUtc)
        };
    }

    private static string BuildUrl(string baseUrl, string query)
    {
        var builder = new UriBuilder(baseUrl);
        var existingQuery = builder.Query.TrimStart('?');
        builder.Query = string.IsNullOrEmpty(existingQuery) ? query : $"{existingQuery}&{query}";
        return builder.Uri.AbsoluteUri;
    }

    private static DateTime NormalizeUtcTimestamp(DateTime value, string parameterName)
    {
        if (value == default)
            throw new ArgumentException("Timestamp must not be the default value", parameterName);
        if (value.Kind == DateTimeKind.Local)
            throw new ArgumentException("Local timestamps are not accepted; supply UTC or SQL Server Unspecified time", parameterName);
        return value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value;
    }

    private static string ToVnPayDate(DateTime utcDateTime)
    {
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return new DateTimeOffset(utc).ToOffset(VietnamOffset).ToString(VnPayDateFormat, CultureInfo.InvariantCulture);
    }

    private static bool TryParseVnPayDate(string? value, out DateTime utcDateTime)
    {
        if (DateTime.TryParseExact(value, VnPayDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var localDateTime))
        {
            utcDateTime = new DateTimeOffset(DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified), VietnamOffset).UtcDateTime;
            return true;
        }
        utcDateTime = default;
        return false;
    }

    private static string? GetParameter(IReadOnlyDictionary<string, string> parameters, string key)
    {
        return parameters.TryGetValue(key, out var value) ? value : null;
    }

    private static MockPaymentPageInfo InvalidPage(string message)
    {
        return new MockPaymentPageInfo { IsValid = false, Message = message };
    }

    private GatewayRefundResult StoreRefundResult(GatewayRefundRequest request, GatewayRefundResult result)
    {
        _store.SaveRefund(request, result);
        return _store.TryGetRefund(request.RefundId, out var stored) ? InMemoryGatewayTransactionStore.CopyRefundResult(stored!.Result) : InMemoryGatewayTransactionStore.CopyRefundResult(result);
    }

    private async Task SendIpnAsync(IReadOnlyDictionary<string, string> parameters)
    {
        var ipnUrl = BuildUrl(_options.IpnUrl, VnPaySignature.BuildQueryString(parameters));
        var sendCount = _options.SendDuplicateIpn ? 2 : 1;
        var client = _httpClientFactory.CreateClient();
        for (var attempt = 0; attempt < sendCount; attempt++)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var response = await client.GetAsync(ipnUrl, timeout.Token);
                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning("Mock VNPay IPN returned HTTP {StatusCode}", (int)response.StatusCode);
            }
            catch (Exception exception)
            {
                _logger.LogWarning("Mock VNPay IPN delivery failed with {ExceptionType}; the browser return will continue", exception.GetType().Name);
            }
        }
    }
}