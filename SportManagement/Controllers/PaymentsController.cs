using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Requests;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Starts VNPay payments and shows payment history. Gateway callbacks stay in VnPayCallbackController.
/// <summary>Payment endpoints for signed-in users.</summary>
[ApiController]
[Route("api/payments")]
[Authorize]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    /// <summary>Creates a payment for a Pending booking and returns the gateway URL to redirect the player to.</summary>
    [HttpPost]
    public async Task<ActionResult<CreatePaymentResponseDto>> Create([FromBody] CreatePaymentDto request)
    {
        // RULE: The amount is always taken from the booking on the server; CreatePaymentDto.Amount is ignored.
        // ASSUMPTION: VNPay is the only online method, so it is the default when the client sends none.
        var method = request.PaymentMethod ?? PaymentMethod.VNPay;
        return Ok(await _paymentService.CreatePaymentAsync(request.BookingId, User.GetUserId(), method, GetClientIp()));
    }

    /// <summary>Gets a payment of the signed-in user's booking.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentResponseDto>> GetById(Guid id)
        => Ok(await _paymentService.GetByIdAsync(id, User.GetUserId()));

    /// <summary>Lists the payments of a booking.</summary>
    [HttpGet("by-booking/{bookingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<PaymentResponseDto>>> GetByBooking(Guid bookingId)
        => Ok(await _paymentService.GetByBookingIdAsync(bookingId, User.GetUserId()));

    /// <summary>Lists the signed-in user's payment and refund transactions.</summary>
    [HttpGet("history")]
    public async Task<ActionResult<PagedResultDto<TransactionHistoryRowDto>>> GetHistory([FromQuery] PaginationParams pagination)
        => Ok(await _paymentService.GetTransactionHistoryAsync(User.GetUserId(), pagination));

    private string GetClientIp()
    {
        var address = HttpContext.Connection.RemoteIpAddress;
        if (address is null)
            return string.Empty;

        // RULE: VNPay expects an IPv4 address; local IPv6 loopback (::1) is sent as 127.0.0.1.
        if (IPAddress.IsLoopback(address))
            return IPAddress.Loopback.ToString();

        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }
}
