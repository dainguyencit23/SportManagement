/*
 * Implements the VNPay-shaped gateway boundary with local transaction state and a Development mock payment page.
 * It builds and verifies the same signed vnp_ parameters as VNPay, but payment outcomes and refunds are simulated.
 * A real sandbox adapter must replace mock actions/IPN transport while reusing the signature and conversion rules.
 */
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using Microsoft.Extensions.Options;
using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Exceptions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

/// <summary>Implements VNPay-shaped payments and refunds without contacting a live merchant account.</summary>
/// <remarks>Mock transactions are process-local; only the future application's IPN handler may change application payment state.</remarks>
public sealed class MockVnPayGateway : IPaymentGateway
{
    /// <summary>Fixed Vietnam offset used by VNPay protocol dates; Vietnam does not observe daylight-saving changes.</summary>
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    /// <summary>Culture-independent VNPay timestamp format in GMT+7.</summary>
    private const string VnPayDateFormat = "yyyyMMddHHmmss";

    /// <summary>Configuration section values for the VNPay-shaped mock.</summary>
    private readonly VnPayOptions _options;

    /// <summary>Factory used to send signed mock IPN GET requests without coupling to Wave 4 endpoints.</summary>
    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>Logger for non-fatal mock IPN delivery failures; parameter values and signing secrets are never logged.</summary>
    private readonly ILogger<MockVnPayGateway> _logger;

    /// <summary>Process-local transaction/refund storage shared by the singleton gateway and mock controller.</summary>
    private readonly InMemoryGatewayTransactionStore _store;

    /// <summary>Per-refund scripted responses used by local tests; never exposed through IPaymentGateway.</summary>
    private readonly ConcurrentDictionary<Guid, GatewayRefundResult> _scriptedRefundResults = new();

    /// <summary>Initializes the mock with configuration, HTTP transport, logging, and singleton in-memory state.</summary>
    /// <param name="options">Bound PaymentGateway settings, validated when operations are used.</param>
    /// <param name="httpClientFactory">Factory for best-effort IPN GET requests.</param>
    /// <param name="logger">Logger that records IPN delivery failures without logging signed parameters.</param>
    /// <param name="store">Singleton process-local transaction store.</param>
    public MockVnPayGateway(
        IOptions<VnPayOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<MockVnPayGateway> logger,
        InMemoryGatewayTransactionStore store)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _store = store;
    }

    /// <summary>Provides the only direct clock read used for mock expiry and processing timestamps.</summary>
    private DateTime UtcNow => DateTime.UtcNow;

    /// <summary>Builds or retrieves the signed URL for PaymentService.CreatePaymentAsync.</summary>
    /// <param name="request">PaymentId, decimal whole-VND amount, caller timestamps, order description, and client IP.</param>
    /// <returns>The idempotent merchant reference, payment URL, and normalized UTC expiry.</returns>
    /// <exception cref="ArgumentException">The request is null, amounts are fractional/non-positive, or timestamps are invalid.</exception>
    /// <exception cref="InvalidOperationException">Required PaymentGateway configuration is invalid.</exception>
    public Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();

        if (request.PaymentId == Guid.Empty)
            throw new ArgumentException("Payment ID must not be empty.", nameof(request));
        // TEAM-DECISION: whole VND only; VNPay's x100 field has no role in accepting fractional interface amounts.
        ValidateWholeVndAmount(request.Amount, nameof(request.Amount), "Payment amount");
        if (string.IsNullOrWhiteSpace(request.OrderInfo))
            throw new ArgumentException("Order information is required.", nameof(request));
        if (!IPAddress.TryParse(request.ClientIp, out _))
            throw new ArgumentException("Client IP must be a valid IPv4 or IPv6 address.", nameof(request));

        var createdAtUtc = NormalizeUtcTimestamp(request.CreatedAtUtc, nameof(request.CreatedAtUtc));
        var expiresAtUtc = NormalizeUtcTimestamp(request.ExpiresAtUtc, nameof(request.ExpiresAtUtc));
        if (expiresAtUtc <= createdAtUtc)
            throw new ArgumentException("Payment expiry must be later than payment creation.", nameof(request));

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

        // RULE: PaymentId is the idempotency key. Atomic insertion makes racing requests compare against one winner,
        // so identical retries reuse its URL and a conflicting retry cannot silently charge a different amount.
        var stored = _store.GetOrAddPayment(request.PaymentId, normalizedRequest, () => new StoredGatewayTransaction
        {
            Request = normalizedRequest,
            PaymentResult = result
        });

        return Task.FromResult(stored.PaymentResult);
    }

    /// <summary>Verifies the callback parameter set and signature before exposing callback data to PaymentService.</summary>
    /// <param name="parameters">All raw vnp_ query parameters, including vnp_SecureHash.</param>
    /// <returns>Only IsSignatureValid is meaningful when false; false also means the parameter set is unacceptable.</returns>
    /// <exception cref="InvalidOperationException">PaymentGateway signing configuration is missing or malformed.</exception>
    public Task<GatewayCallbackResult> VerifyCallbackAsync(IReadOnlyDictionary<string, string> parameters)
    {
        _options.Validate();
        if (!VnPaySignature.VerifyCallbackSignature(parameters, _options.HashSecret))
            return Task.FromResult(new GatewayCallbackResult { IsSignatureValid = false });

        // ADDED: A valid signature is not sufficient if it targets a different merchant account.
        if (!string.Equals(GetParameter(parameters, "vnp_TmnCode"), _options.TmnCode, StringComparison.Ordinal))
            return Task.FromResult(new GatewayCallbackResult { IsSignatureValid = false });

        var result = new GatewayCallbackResult
        {
            IsSignatureValid = true,
            MerchantReference = GetParameter(parameters, "vnp_TxnRef"),
            ResponseCode = GetParameter(parameters, "vnp_ResponseCode"),
            BankCode = GetParameter(parameters, "vnp_BankCode"),
            GatewayTransactionNo = GetParameter(parameters, "vnp_TransactionNo"),
            IsSuccess = GetParameter(parameters, "vnp_ResponseCode") == "00" &&
                        GetParameter(parameters, "vnp_TransactionStatus") == "00"
        };

        var amountText = GetParameter(parameters, "vnp_Amount");
        if (long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amountX100))
            result.Amount = amountX100 / 100m;

        var payDate = GetParameter(parameters, "vnp_PayDate");
        if (TryParseVnPayDate(payDate, out var paidAtUtc))
            result.PaidAtUtc = paidAtUtc;

        return Task.FromResult(result);
    }

    /// <summary>Returns the current mock transaction state to PaymentService or RefundService.</summary>
    /// <param name="request">Merchant reference and original transaction creation timestamp.</param>
    /// <returns>NotFound, Pending, Succeeded, or Failed with available amount and UTC payment data.</returns>
    /// <exception cref="ArgumentException">The merchant reference is empty or transaction timestamp is invalid.</exception>
    /// <exception cref="InvalidOperationException">PaymentGateway configuration is invalid.</exception>
    public Task<GatewayTransactionResult> QueryAsync(GatewayQueryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (string.IsNullOrWhiteSpace(request.MerchantReference))
            throw new ArgumentException("Merchant reference is required.", nameof(request));
        var transactionDateUtc = NormalizeUtcTimestamp(request.TransactionDateUtc, nameof(request.TransactionDateUtc));

        if (!_store.TryGetTransaction(request.MerchantReference, out var transaction))
        {
            return Task.FromResult(new GatewayTransactionResult { Status = GatewayTransactionStatus.NotFound });
        }

        if (transaction!.Request.CreatedAtUtc != transactionDateUtc)
            return Task.FromResult(new GatewayTransactionResult { Status = GatewayTransactionStatus.NotFound });

        lock (transaction.SyncRoot)
        {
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

    /// <summary>Queries a previously submitted refund without sending another refund request.</summary>
    /// <param name="request">Refund ID, original merchant reference, and original transaction date in UTC.</param>
    /// <returns>The stored refund outcome, or NotFound only when the mock has never seen this RefundId.</returns>
    /// <exception cref="ArgumentException">The refund ID or query identity is invalid.</exception>
    /// <exception cref="InvalidOperationException">PaymentGateway configuration is invalid.</exception>
    public Task<GatewayRefundResult> QueryRefundAsync(GatewayRefundQueryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (request.RefundId == Guid.Empty)
            throw new ArgumentException("Refund ID must not be empty.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.MerchantReference))
            throw new ArgumentException("Merchant reference is required.", nameof(request));
        var transactionDateUtc = NormalizeUtcTimestamp(request.TransactionDateUtc, nameof(request.TransactionDateUtc));

        // ASSUMPTION: A real adapter will map this lookup to VNPay's transaction query; that mapping is not verified.
        var refundLock = _store.GetRefundLock(request.RefundId);
        lock (refundLock)
        {
            if (!_store.TryGetRefund(request.RefundId, out var storedRefund))
            {
                return Task.FromResult(new GatewayRefundResult
                {
                    Status = GatewayRefundStatus.NotFound,
                    ResponseCode = "91",
                    Message = "Refund not found; submitting this RefundId is safe."
                });
            }

            if (!string.Equals(storedRefund!.MerchantReference, request.MerchantReference, StringComparison.Ordinal) ||
                storedRefund.TransactionDateUtc != transactionDateUtc)
            {
                throw new ArgumentException("Refund query does not match the stored refund identity.", nameof(request));
            }

            return Task.FromResult(InMemoryGatewayTransactionStore.CopyRefundResult(storedRefund.Result));
        }
    }

    /// <summary>Processes an idempotent mock refund after RefundService has approved the business request.</summary>
    /// <param name="request">RefundId, original transaction identity/date, whole-VND amount, reason, and requester.</param>
    /// <returns>The first result for RefundId; Pending remains an uncertain outcome and is not converted to failure.</returns>
    /// <exception cref="ArgumentException">The refund ID, amount format, merchant reference, or UTC date is invalid.</exception>
    /// <exception cref="InvalidOperationException">The request has invalid text or required gateway configuration is invalid.</exception>
    public Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _options.Validate();
        if (request.RefundId == Guid.Empty)
            throw new ArgumentException("Refund ID must not be empty.", nameof(request));
        // TEAM-DECISION: whole VND only; malformed amounts are programmer/input errors, not gateway business failures.
        ValidateWholeVndAmount(request.Amount, nameof(request.Amount), "Refund amount");
        if (string.IsNullOrWhiteSpace(request.MerchantReference) ||
            string.IsNullOrWhiteSpace(request.GatewayTransactionNo))
            throw new ArgumentException("Merchant and gateway transaction references are required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.RequestedBy))
            throw new InvalidOperationException("Refund requester is required.");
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

        // In the real product RefundService calls this only after admin approval; that approval is not gateway logic.
        var refundLock = _store.GetRefundLock(request.RefundId);
        lock (refundLock)
        {
            if (_store.TryGetRefund(request.RefundId, out var previousRefund))
            {
                // RULE: Identical RefundId parameters return the original result; changed refund identity gets 94.
                // ADDED: Replay identity also includes the original gateway transaction number and payment date.
                if (!string.Equals(previousRefund!.MerchantReference, request.MerchantReference, StringComparison.Ordinal) ||
                    previousRefund.Amount != request.Amount ||
                    previousRefund.IsFullRefund != request.IsFullRefund ||
                    !string.Equals(previousRefund.GatewayTransactionNo, normalizedRequest.GatewayTransactionNo, StringComparison.Ordinal) ||
                    previousRefund.TransactionDateUtc != normalizedRequest.TransactionDateUtc)
                {
                    return Task.FromResult(new GatewayRefundResult
                    {
                        Status = GatewayRefundStatus.Failed,
                        ResponseCode = "94",
                        Message = "RefundId was already used with different parameters.",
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
                    Message = "Original transaction not found."
                }));
            }

            lock (transaction!.SyncRoot)
            {
                if (transaction.Status != GatewayTransactionStatus.Succeeded ||
                    transaction.GatewayTransactionNo != normalizedRequest.GatewayTransactionNo ||
                    transaction.Request.CreatedAtUtc != transactionDateUtc)
                {
                    return Task.FromResult(StoreRefundResult(normalizedRequest, new GatewayRefundResult
                    {
                        Status = GatewayRefundStatus.Failed,
                        ResponseCode = "91",
                        Message = "Successful original transaction not found."
                    }));
                }

                var refundableAmount = transaction.Request.Amount - transaction.RefundedAmount;
                // ASSUMPTION: Codes 91, 93, and 94 are the simplified mock refund subset; VNPay mapping is not verified.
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
                    // RULE: Pending is an unknown outcome, not a rejection; reserve its amount to prevent over-refunding.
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

    /// <summary>Scripts the next result for one refund ID, primarily for tests of Pending and business error handling.</summary>
    /// <param name="refundId">The non-empty RefundId that should receive the scripted result.</param>
    /// <param name="result">The result to return and persist when RefundAsync first processes that ID.</param>
    /// <exception cref="ArgumentException">The refund ID is empty, the result is null, or its status is NotFound.</exception>
    public void ScriptRefundResult(Guid refundId, GatewayRefundResult result)
    {
        if (refundId == Guid.Empty)
            throw new ArgumentException("Refund ID must not be empty.", nameof(refundId));
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status == GatewayRefundStatus.NotFound)
            throw new ArgumentException("NotFound is reserved for QueryRefundAsync when the RefundId has never been seen.", nameof(result));
        _scriptedRefundResults[refundId] = result;
    }

    /// <summary>Resolves a scripted Pending refund while preserving the original per-transaction balance lock.</summary>
    /// <param name="refundId">The ID of a refund previously stored with Pending status.</param>
    /// <param name="outcome">The terminal Succeeded or Failed outcome to store.</param>
    /// <exception cref="ArgumentException">The refund ID is empty or outcome is not Succeeded/Failed.</exception>
    /// <exception cref="InvalidOperationException">The refund does not exist, is not Pending, or its payment is missing.</exception>
    public void ResolvePendingRefund(Guid refundId, GatewayRefundStatus outcome)
    {
        if (refundId == Guid.Empty)
            throw new ArgumentException("Refund ID must not be empty.", nameof(refundId));
        if (outcome is not (GatewayRefundStatus.Succeeded or GatewayRefundStatus.Failed))
            throw new ArgumentException("A pending refund can only resolve to Succeeded or Failed.", nameof(outcome));

        var refundLock = _store.GetRefundLock(refundId);
        lock (refundLock)
        {
            if (!_store.TryGetRefund(refundId, out var storedRefund) ||
                storedRefund!.Result.Status != GatewayRefundStatus.Pending)
            {
                throw new InvalidOperationException("The refund is not Pending.");
            }

            if (!_store.TryGetTransaction(storedRefund.MerchantReference, out var transaction))
                throw new InvalidOperationException("The original mock transaction was not found.");

            lock (transaction!.SyncRoot)
            {
                if (storedRefund.Result.Status != GatewayRefundStatus.Pending)
                    throw new InvalidOperationException("The refund is not Pending.");

                if (outcome == GatewayRefundStatus.Failed)
                    transaction.RefundedAmount -= storedRefund.Amount;

                // ASSUMPTION: The simplified refund codes have no generic terminal-failure code; scripted failure leaves it empty.
                storedRefund.Result = new GatewayRefundResult
                {
                    Status = outcome,
                    ResponseCode = outcome == GatewayRefundStatus.Succeeded ? "00" : string.Empty,
                    Message = outcome == GatewayRefundStatus.Succeeded
                        ? "Refund completed successfully."
                        : "Scripted refund failure was confirmed.",
                    ProcessedAtUtc = UtcNow,
                    GatewayTransactionNo = transaction.GatewayTransactionNo ?? string.Empty
                };
            }
        }
    }

    /// <summary>Verifies a signed payment-link request and returns values safe for the Development-only page to display.</summary>
    /// <param name="parameters">All raw vnp_ payment-link parameters, including vnp_SecureHash.</param>
    /// <returns>Page details marked invalid for tampering, unknown transactions, malformed values, or expiry.</returns>
    public MockPaymentPageInfo GetMockPaymentPageInfo(IReadOnlyDictionary<string, string> parameters)
    {
        _options.Validate();
        if (!VnPaySignature.VerifyPaymentLinkSignature(parameters, _options.HashSecret))
            return InvalidPage("This payment link has an invalid signature and cannot be used.");

        var merchantReference = GetParameter(parameters, "vnp_TxnRef");
        if (string.IsNullOrWhiteSpace(merchantReference) ||
            !_store.TryGetTransaction(merchantReference, out var transaction))
            return InvalidPage("This payment link does not identify a stored mock transaction.");

        var amountText = GetParameter(parameters, "vnp_Amount");
        var expireDateText = GetParameter(parameters, "vnp_ExpireDate");
        var expectedAmountX100 = (long)(transaction!.Request.Amount * 100m);
        if (!long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amountX100) ||
            amountX100 != expectedAmountX100 ||
            GetParameter(parameters, "vnp_TmnCode") != _options.TmnCode ||
            GetParameter(parameters, "vnp_OrderInfo") != transaction.Request.OrderInfo ||
            !TryParseVnPayDate(expireDateText, out var expiresAtUtc) ||
            !string.Equals(expireDateText, ToVnPayDate(transaction.Request.ExpiresAtUtc), StringComparison.Ordinal))
        {
            return InvalidPage("Payment link values do not match the stored mock transaction.");
        }

        // VNPay timestamps carry second precision; expiry is checked against that signed GMT+7 value.
        return new MockPaymentPageInfo
        {
            IsValid = true,
            Message = expiresAtUtc <= UtcNow ? "This payment has expired; no action can be taken." : string.Empty,
            IsExpired = expiresAtUtc <= UtcNow,
            OrderInfo = transaction.Request.OrderInfo,
            Amount = transaction.Request.Amount,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    /// <summary>Rejects non-positive, fractional, and x100-overflowing VND values before protocol conversion.</summary>
    /// <param name="amount">The decimal amount in VND, before the adapter's x100 conversion.</param>
    /// <param name="parameterName">The request member name reported for invalid input.</param>
    /// <param name="displayName">The payment or refund label used in the validation error.</param>
    /// <exception cref="ArgumentException">The amount is not positive whole VND or cannot fit VNPay's integer field.</exception>
    private static void ValidateWholeVndAmount(decimal amount, string parameterName, string displayName)
    {
        if (amount <= 0 || decimal.Truncate(amount) != amount || amount > long.MaxValue / 100m)
            throw new ArgumentException($"{displayName} must be a positive whole-VND value within VNPay's supported range.", parameterName);
    }

    /// <summary>Completes a mock payment action, sends its signed IPN, and returns the signed browser redirect URL.</summary>
    /// <param name="parameters">The original signed vnp_ payment-link parameters submitted by the mock form.</param>
    /// <param name="responseCode">00, 24, 51, or 11 for success, cancel, insufficient funds, or expiry.</param>
    /// <returns>The configured ReturnUrl with signed VNPay result parameters.</returns>
    /// <exception cref="ArgumentException">The result code is not one of the supported mock outcomes.</exception>
    /// <exception cref="InvalidOperationException">The payment link is invalid, unknown, or expired.</exception>
    public async Task<string> CompleteMockPaymentAsync(
        IReadOnlyDictionary<string, string> parameters,
        string responseCode)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _options.Validate();
        // ASSUMPTION: The mock supports the documented subset: 00 success, 24 cancelled, 51 insufficient, 11 expired, 99 other error.
        if (responseCode is not ("00" or "24" or "51" or "11" or "99"))
            throw new ArgumentException("Unsupported mock payment result code.", nameof(responseCode));

        var pageInfo = GetMockPaymentPageInfo(parameters);
        if (!pageInfo.IsValid)
            throw new InvalidOperationException(pageInfo.Message);
        if (pageInfo.IsExpired)
            throw new InvalidOperationException("The payment has expired and cannot be completed.");

        var merchantReference = GetParameter(parameters, "vnp_TxnRef");
        if (string.IsNullOrWhiteSpace(merchantReference)
            || !_store.TryGetTransaction(merchantReference, out var transaction))
            throw new InvalidOperationException("Mock transaction was not found.");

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

                // The gateway's mock transaction records the selected outcome; only Wave 4's IPN handler may update app payment state.
                transaction.Status = isSuccess ? GatewayTransactionStatus.Succeeded : GatewayTransactionStatus.Failed;
                transaction.GatewayTransactionNo = gatewayTransactionNo;
                transaction.ResponseCode = responseCode;
                transaction.PaidAtUtc = paidAtUtc;
                transaction.FinalCallbackParameters = resultParameters;
                finalParameters = resultParameters;
            }
        }

        // RULE: IPN is the state-changing callback; ReturnUrl is display-only for Wave 4 and may currently return 404.
        await SendIpnAsync(finalParameters);
        return BuildUrl(_options.ReturnUrl, VnPaySignature.BuildQueryString(finalParameters));
    }

    /// <summary>Creates all signed VNPay payment-request fields using only caller-provided payment timestamps.</summary>
    /// <param name="request">Validated payment values with normalized UTC DateTime kinds.</param>
    /// <param name="merchantReference">PaymentId in VNPay's allowed 32-character N format.</param>
    /// <returns>Raw VNPay payment parameters before adding vnp_SecureHash.</returns>
    private Dictionary<string, string> BuildPaymentParameters(
        GatewayPaymentRequest request,
        string merchantReference)
    {
        // RULE: VNPay requires integer x100 minor units: 400,000 VND becomes 40000000; fractional VND is rejected above.
        var amountX100 = checked((long)(request.Amount * 100m));

        // RULE: VNPay dates are GMT+7. CreatedAtUtc/ExpiresAtUtc come from PaymentService so refund dates match exactly.
        // ASSUMPTION: Vietnam has no daylight-saving time; a fixed +7-hour offset avoids OS time-zone database differences.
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

    /// <summary>Builds a URL by appending an encoded query to an absolute configured endpoint.</summary>
    /// <param name="baseUrl">An absolute HTTP or HTTPS configured URL.</param>
    /// <param name="query">An already URL-encoded parameter sequence without a leading question mark.</param>
    /// <returns>The absolute URL with the query appended.</returns>
    private static string BuildUrl(string baseUrl, string query)
    {
        var builder = new UriBuilder(baseUrl);
        var existingQuery = builder.Query.TrimStart('?');
        builder.Query = string.IsNullOrEmpty(existingQuery) ? query : $"{existingQuery}&{query}";
        return builder.Uri.AbsoluteUri;
    }

    /// <summary>Normalizes caller timestamps to UTC while handling SQL Server's Unspecified DateTime kind.</summary>
    /// <param name="value">A non-default UTC or Unspecified timestamp; Local timestamps are rejected.</param>
    /// <param name="parameterName">The request property name reported for invalid input.</param>
    /// <returns>The same instant with DateTimeKind.Utc.</returns>
    /// <exception cref="ArgumentException">The date is default or has Local kind.</exception>
    private static DateTime NormalizeUtcTimestamp(DateTime value, string parameterName)
    {
        if (value == default)
            throw new ArgumentException("Timestamp must not be the default value.", parameterName);
        if (value.Kind == DateTimeKind.Local)
            throw new ArgumentException("Local timestamps are not accepted; supply UTC or SQL Server Unspecified time.", parameterName);

        // SQL Server materializes datetime values with Kind=Unspecified although these persisted values are UTC.
        return value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value;
    }

    /// <summary>Formats a UTC instant as VNPay's local Vietnam timestamp.</summary>
    /// <param name="utcDateTime">The normalized UTC timestamp supplied by the caller or generated for a mock outcome.</param>
    /// <returns>A yyyyMMddHHmmss timestamp representing the same instant at GMT+7.</returns>
    private static string ToVnPayDate(DateTime utcDateTime)
    {
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return new DateTimeOffset(utc).ToOffset(VietnamOffset).ToString(VnPayDateFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>Parses a VNPay GMT+7 timestamp and converts it to UTC.</summary>
    /// <param name="value">The raw yyyyMMddHHmmss value.</param>
    /// <param name="utcDateTime">Receives the converted UTC timestamp when parsing succeeds.</param>
    /// <returns>True when the input exactly matches the VNPay date format.</returns>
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

    /// <summary>Looks up a parameter with ordinal, case-sensitive VNPay naming.</summary>
    /// <param name="parameters">The raw vnp_ parameter map.</param>
    /// <param name="key">The exact VNPay parameter name.</param>
    /// <returns>The parameter value or null if absent.</returns>
    private static string? GetParameter(IReadOnlyDictionary<string, string> parameters, string key)
    {
        return parameters.TryGetValue(key, out var value) ? value : null;
    }

    /// <summary>Creates an invalid page model that contains no untrusted parameter values.</summary>
    /// <param name="message">A safe reason to show to the developer/player.</param>
    /// <returns>A page model that must not render payment action buttons.</returns>
    private static MockPaymentPageInfo InvalidPage(string message)
    {
        return new MockPaymentPageInfo { IsValid = false, Message = message };
    }

    /// <summary>Stores and returns the first refund result and request identity for an idempotency key.</summary>
    /// <param name="request">The original normalized request retained for conflict detection and status queries.</param>
    /// <param name="result">The result to persist.</param>
    /// <returns>A copy of the stored result.</returns>
    private GatewayRefundResult StoreRefundResult(GatewayRefundRequest request, GatewayRefundResult result)
    {
        _store.SaveRefund(request, result);
        return _store.TryGetRefund(request.RefundId, out var stored)
            ? InMemoryGatewayTransactionStore.CopyRefundResult(stored!.Result)
            : InMemoryGatewayTransactionStore.CopyRefundResult(result);
    }

    /// <summary>Sends one or two signed mock IPN GETs and logs network failures without failing the browser flow.</summary>
    /// <param name="parameters">The signed return/IPN result values; they are not logged.</param>
    /// <returns>A task completed after best-effort IPN delivery.</returns>
    private async Task SendIpnAsync(IReadOnlyDictionary<string, string> parameters)
    {
        var ipnUrl = BuildUrl(_options.IpnUrl, VnPaySignature.BuildQueryString(parameters));
        var sendCount = _options.SendDuplicateIpn ? 2 : 1;
        var client = _httpClientFactory.CreateClient();
        for (var attempt = 0; attempt < sendCount; attempt++)
        {
            try
            {
                // The mock must not hang for HttpClient's default 100 seconds while Wave 4's IPN endpoint is absent or slow.
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var response = await client.GetAsync(ipnUrl, timeout.Token);
                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning("Mock VNPay IPN returned HTTP {StatusCode}; the Wave 4 endpoint may not exist yet.", (int)response.StatusCode);
            }
            catch (Exception exception)
            {
                // Until Wave 4 implements the IPN route, a local 404 or connection failure is expected and non-fatal.
                _logger.LogWarning("Mock VNPay IPN delivery failed with {ExceptionType}; the browser return will continue.", exception.GetType().Name);
            }
        }
    }
}
