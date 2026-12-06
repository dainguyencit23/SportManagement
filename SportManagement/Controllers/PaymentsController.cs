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

    [HttpPost]
    public async Task<ActionResult<CreatePaymentResponseDto>> Create([FromBody] CreatePaymentDto request)
    {
        var method = request.PaymentMethod ?? PaymentMethod.VNPay;
        return Ok(await _paymentService.CreatePaymentAsync(request.BookingId, User.GetUserId(), method, GetClientIp()));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentResponseDto>> GetById(Guid id)
        => Ok(await _paymentService.GetByIdAsync(id, User.GetUserId()));

    [HttpGet("by-booking/{bookingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<PaymentResponseDto>>> GetByBooking(Guid bookingId)
        => Ok(await _paymentService.GetByBookingIdAsync(bookingId, User.GetUserId()));

    [HttpGet("history")]
    public async Task<ActionResult<PagedResultDto<TransactionHistoryRowDto>>> GetHistory([FromQuery] PaginationParams pagination)
        => Ok(await _paymentService.GetTransactionHistoryAsync(User.GetUserId(), pagination));

    private string GetClientIp()
    {
        var address = HttpContext.Connection.RemoteIpAddress;
        if (address is null)
            return string.Empty;

        if (IPAddress.IsLoopback(address))
            return IPAddress.Loopback.ToString();

        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }
}
