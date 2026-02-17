using Microsoft.AspNetCore.Mvc;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Public endpoints for delivery zone information and fee calculation.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/delivery-zones")]
    public class DeliveryZonesController : ControllerBase
    {
        private readonly IDeliveryFeeService _deliveryFeeService;

        public DeliveryZonesController(IDeliveryFeeService deliveryFeeService)
        {
            _deliveryFeeService = deliveryFeeService;
        }

        /// <summary>
        /// Get all active delivery zones. Allows frontend to display available zones and fees.
        /// In GLOBAL_FEE mode, the globalFee is used but zones are still returned for display.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<List<DeliveryZoneDTO>>> GetDeliveryZones()
        {
            var config = await _deliveryFeeService.GetConfigAsync();
            var zones = await _deliveryFeeService.GetActiveZonesAsync();

            // Determine the effective fee based on config mode
            var useGlobalFee = config.Mode == DeliveryFeeMode.GlobalFee;

            var result = zones.Select(z => new DeliveryZoneDTO
            {
                Id = z.Id,
                Governorate = z.Governorate,
                Areas = z.Areas.OrderBy(a => a.AreaName).Select(a => new DeliveryAreaDTO
                {
                    Id = a.Id,
                    Name = a.AreaName,
                    AreaFee = a.AreaFee,
                    AreaEstimatedDeliveryDays = a.AreaEstimatedDeliveryDays,
                    EffectiveFee = useGlobalFee 
                        ? config.GlobalFee 
                        : (a.AreaFee ?? z.DeliveryFee),
                    EffectiveDeliveryDays = useGlobalFee 
                        ? config.DefaultEstimatedDeliveryDays 
                        : (a.AreaEstimatedDeliveryDays ?? z.EstimatedDeliveryDays)
                }).ToList(),
                DeliveryFee = useGlobalFee ? config.GlobalFee : z.DeliveryFee,
                EstimatedDeliveryDays = useGlobalFee 
                    ? config.DefaultEstimatedDeliveryDays 
                    : z.EstimatedDeliveryDays,
                IsActive = z.IsActive
            }).ToList();

            return Ok(result);
        }

        /// <summary>
        /// Calculate delivery fee for a specific address.
        /// In GLOBAL_FEE mode, returns the global fee regardless of address.
        /// In AREA_BASED mode, looks up the zone matching (governorate + area).
        /// </summary>
        /// <param name="governorate">One of Kuwait's 6 governorates (required).</param>
        /// <param name="area">The area/locality within the governorate (required).</param>
        [HttpGet("calculate")]
        public async Task<IActionResult> CalculateDeliveryFee(
            [FromQuery] string governorate,
            [FromQuery] string area)
        {
            if (string.IsNullOrWhiteSpace(governorate))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Validation Error",
                    Detail = "Governorate is required.",
                    Status = 400
                });
            }

            if (string.IsNullOrWhiteSpace(area))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Validation Error",
                    Detail = "Area is required.",
                    Status = 400
                });
            }

            var result = await _deliveryFeeService.CalculateFeeAsync(governorate, area);

            if (!result.Success)
            {
                if (result.ErrorCode == "INVALID_GOVERNORATE")
                {
                    return BadRequest(new
                    {
                        errorCode = result.ErrorCode,
                        message = result.ErrorMessage,
                        details = new { governorate = result.Governorate }
                    });
                }

                if (result.ErrorCode == "DELIVERY_AREA_NOT_FOUND")
                {
                    return NotFound(new
                    {
                        errorCode = result.ErrorCode,
                        message = result.ErrorMessage,
                        details = new
                        {
                            governorate = result.Governorate,
                            area = result.Area
                        }
                    });
                }

                return BadRequest(new { message = result.ErrorMessage });
            }

            var modeString = result.Mode switch
            {
                DeliveryFeeMode.GlobalFee => "GLOBAL_FEE",
                DeliveryFeeMode.GovernorateBased => "GOVERNORATE_BASED",
                DeliveryFeeMode.AreaBased => "AREA_BASED",
                _ => "GLOBAL_FEE"
            };

            return Ok(new DeliveryFeeCalculationDTO
            {
                Mode = modeString,
                DeliveryFee = result.DeliveryFee,
                EstimatedDeliveryDays = result.EstimatedDeliveryDays,
                MatchedZoneId = result.MatchedZoneId
            });
        }
    }
}
