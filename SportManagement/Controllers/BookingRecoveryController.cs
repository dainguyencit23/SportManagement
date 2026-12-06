using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Fields.Requests;
using SportManagement.Helpers;
using SportManagement.Services.Interfaces;
using System.Security.Claims;

namespace SportManagement.Controllers
{
    [Route("api/recoveries")]
    [ApiController]
    public class BookingRecoveriesController : ControllerBase
    {
        private const int MinResults = 1;
        private const int MaxResults = 20;

        private readonly IBookingRecoveryService _bookingRecoveryService;
        private readonly IFieldService _fieldService;

        public BookingRecoveriesController(IBookingRecoveryService bookingRecoveryService, IFieldService fieldService)
        {
            _bookingRecoveryService = bookingRecoveryService;
            _fieldService = fieldService;
        }

        [Authorize(Roles = "Owner")]
        [HttpPost("fields/{fieldId:guid}/close")]
        public async Task<ActionResult> CloseField(Guid fieldId, [FromBody] CloseFieldDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            if (dto.FieldId != Guid.Empty && dto.FieldId != fieldId)
                return BadRequest(BaseResponse<FieldClosureResultDto>.Fail("The field ID in the route must match the field ID in the request body."));

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            var result = await _fieldService.CloseAsync(fieldId, userId, dto.Reason);
            return Ok(BaseResponse<FieldClosureResultDto>.Ok(result, "The field was closed and recovery was started for the affected bookings."));
        }

        [Authorize(Roles = "Owner")]
        [HttpPost("fields/{fieldId:guid}/reactivate")]
        public async Task<ActionResult> ReactivateField(Guid fieldId)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            await _fieldService.ReactivateAsync(fieldId, userId);
            return Ok(BaseResponse<string>.Ok(null, "The field is active again."));
        }

        [Authorize(Roles = "Owner")]
        [HttpPost]
        public async Task<ActionResult> Create([FromBody] CreateBookingRecoveryDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            var result = await _bookingRecoveryService.CreateRecoveryAsync(userId, dto);
            var message = result.Options.Count > 0
                ? "Replacement options were sent to the player."
                : "No replacement field was found; the booking was cancelled and refunded.";
            return Ok(BaseResponse<RecoveryOptionResponseDto>.Ok(result, message));
        }

        [Authorize(Roles = "Owner,Player")]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult> GetById(Guid id)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            var recovery = await _bookingRecoveryService.GetByIdAsync(id, userId);
            if (recovery == null)
            {
                return NotFound(BaseResponse<RecoveryOptionResponseDto>.Fail("Recovery not found."));
            }

            // The entity is not returned directly: it has navigation properties. Options are listed by GET {id}/options.
            var response = new RecoveryOptionResponseDto
            {
                RecoveryId = recovery.Id,
                BookingId = recovery.BookingId,
                Reason = recovery.Reason,
                Status = recovery.Status,
                ExpiresAt = recovery.ExpiresAt
            };
            return Ok(BaseResponse<RecoveryOptionResponseDto>.Ok(response, "Success"));
        }

        [Authorize(Roles = "Player")]
        [HttpGet("{id:guid}/options")]
        public async Task<ActionResult> GetOptions(
            Guid id,
            [FromQuery] decimal? maxPrice,
            [FromQuery] Guid? preferredSportCenterId,
            [FromQuery] int maxResults = 5)
        {
            if (maxResults < MinResults || maxResults > MaxResults)
                return BadRequest(BaseResponse<RecoveryOptionResponseDto>.Fail($"maxResults must be between {MinResults} and {MaxResults}."));
            if (maxPrice < 0)
                return BadRequest(BaseResponse<RecoveryOptionResponseDto>.Fail("maxPrice cannot be negative."));

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            var result = await _bookingRecoveryService.GetRecoveryOptionsAsync(id, userId, new RecoverySearchCriteriaDto
            {
                RecoveryId = id,
                MaxPrice = maxPrice,
                PreferredSportCenterId = preferredSportCenterId,
                MaxResults = maxResults
            });
            if (result == null)
            {
                return NotFound(BaseResponse<RecoveryOptionResponseDto>.Fail("Recovery not found."));
            }
            return Ok(BaseResponse<RecoveryOptionResponseDto>.Ok(result, "Success"));
        }

        [Authorize(Roles = "Player")]
        [HttpPost("{id:guid}/accept")]
        public async Task<ActionResult> Accept(Guid id, [FromBody] SelectRecoveryOptionRequestDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            if (dto.SelectedOptionId == null || dto.SelectedOptionId.Value == Guid.Empty)
                return BadRequest(BaseResponse<RecoveryResultDto>.Fail("SelectedOptionId is required."));

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            var result = await _bookingRecoveryService.AcceptAsync(userId, new AcceptRecoveryDto
            {
                RecoveryId = id,
                SelectedOptionId = dto.SelectedOptionId.Value
            });
            if (result.IsSuccess)
            {
                return Ok(BaseResponse<RecoveryResultDto>.Ok(result, result.Message));
            }
            // The option was taken or its price rose meanwhile: the client should reload the options.
            return BadRequest(BaseResponse<RecoveryResultDto>.Fail(result.Message));
        }

        [Authorize(Roles = "Player")]
        [HttpPost("{id:guid}/reject")]
        public async Task<ActionResult> Reject(
            Guid id,
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] OptionalReasonRequestDto? dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized("Invalid token or missing identifier.");
            }

            var result = await _bookingRecoveryService.RejectAsync(userId, new RejectRecoveryDto
            {
                RecoveryId = id,
                Reason = string.IsNullOrWhiteSpace(dto?.Reason) ? null : dto.Reason.Trim()
            });
            if (result.IsSuccess)
            {
                return Ok(BaseResponse<RecoveryResultDto>.Ok(result, result.Message));
            }
            return BadRequest(BaseResponse<RecoveryResultDto>.Fail(result.Message));
        }
    }
}
