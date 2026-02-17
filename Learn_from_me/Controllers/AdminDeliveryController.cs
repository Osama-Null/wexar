using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Admin endpoints for managing delivery zones and configuration.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/admin")]
    [Authorize(Policy = "CanManageDeliveries")]
    public class AdminDeliveryController : ControllerBase
    {
        private readonly IDeliveryFeeService _deliveryFeeService;
        private readonly ILogger<AdminDeliveryController> _logger;

        public AdminDeliveryController(
            IDeliveryFeeService deliveryFeeService,
            ILogger<AdminDeliveryController> logger)
        {
            _deliveryFeeService = deliveryFeeService;
            _logger = logger;
        }

        #region Delivery Zones CRUD

        /// <summary>
        /// Get all delivery zones (including inactive).
        /// </summary>
        [HttpGet("delivery-zones")]
        public async Task<ActionResult<List<DeliveryZoneDTO>>> GetAllZones(
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null)
        {
            var zones = await _deliveryFeeService.GetAllZonesAsync(page, pageSize);

            var result = zones.Select(z => MapZoneToDTO(z)).ToList();

            return Ok(result);
        }

        private static DeliveryZoneDTO MapZoneToDTO(DeliveryZone z)
        {
            return new DeliveryZoneDTO
            {
                Id = z.Id,
                Governorate = z.Governorate,
                Areas = z.Areas.OrderBy(a => a.AreaName).Select(a => new DeliveryAreaDTO
                {
                    Id = a.Id,
                    Name = a.AreaName,
                    AreaFee = a.AreaFee,
                    AreaEstimatedDeliveryDays = a.AreaEstimatedDeliveryDays,
                    EffectiveFee = a.AreaFee ?? z.DeliveryFee,
                    EffectiveDeliveryDays = a.AreaEstimatedDeliveryDays ?? z.EstimatedDeliveryDays
                }).ToList(),
                DeliveryFee = z.DeliveryFee,
                EstimatedDeliveryDays = z.EstimatedDeliveryDays,
                IsActive = z.IsActive
            };
        }

        /// <summary>
        /// Get a specific delivery zone by ID.
        /// </summary>
        [HttpGet("delivery-zones/{id:int}")]
        public async Task<ActionResult<DeliveryZoneDTO>> GetZone(int id)
        {
            var zone = await _deliveryFeeService.GetZoneByIdAsync(id);
            if (zone == null)
            {
                return NotFound();
            }

            return Ok(MapZoneToDTO(zone));
        }

        /// <summary>
        /// Create a new delivery zone.
        /// </summary>
        [HttpPost("delivery-zones")]
        public async Task<IActionResult> CreateZone([FromBody] DeliveryZoneCreateDTO model)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            // Validate governorate
            if (!KuwaitGovernorates.IsValid(model.Governorate))
            {
                return BadRequest(new
                {
                    Message = $"'{model.Governorate}' is not a valid Kuwait governorate. " +
                              $"Valid values: {string.Join(", ", KuwaitGovernorates.CanonicalNames)}"
                });
            }

            // Validate areas: must not contain duplicates or blanks
            var cleanedAreas = model.Areas
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .ToList();

            var duplicates = cleanedAreas
                .GroupBy(a => a.ToLowerInvariant())
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicates.Count > 0)
            {
                return BadRequest(new { Message = $"Duplicate areas in request: {string.Join(", ", duplicates)}" });
            }

            var (zone, error) = await _deliveryFeeService.CreateZoneAsync(
                model.Governorate,
                cleanedAreas,
                model.DeliveryFee,
                model.EstimatedDeliveryDays);

            if (error != null)
            {
                if (error.Contains("already exist"))
                {
                    return Conflict(new { Message = error });
                }
                return BadRequest(new { Message = error });
            }

            return CreatedAtAction(nameof(GetZone), new { id = zone!.Id }, MapZoneToDTO(zone));
        }

        /// <summary>
        /// Update an existing delivery zone.
        /// </summary>
        [HttpPut("delivery-zones/{id:int}")]
        public async Task<ActionResult<DeliveryZoneDTO>> UpdateZone(int id, [FromBody] DeliveryZoneUpdateDTO model)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            // Validate governorate
            if (!KuwaitGovernorates.IsValid(model.Governorate))
            {
                return BadRequest(new
                {
                    Message = $"'{model.Governorate}' is not a valid Kuwait governorate. " +
                              $"Valid values: {string.Join(", ", KuwaitGovernorates.CanonicalNames)}"
                });
            }

            // Validate areas
            var cleanedAreas = model.Areas
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .ToList();

            var duplicates = cleanedAreas
                .GroupBy(a => a.ToLowerInvariant())
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicates.Count > 0)
            {
                return BadRequest(new { Message = $"Duplicate areas in request: {string.Join(", ", duplicates)}" });
            }

            var (zone, error) = await _deliveryFeeService.UpdateZoneAsync(
                id,
                model.Governorate,
                cleanedAreas,
                model.DeliveryFee,
                model.EstimatedDeliveryDays,
                model.IsActive);

            if (error != null)
            {
                if (error.Contains("not found"))
                {
                    return NotFound(new { Message = error });
                }
                if (error.Contains("already exist"))
                {
                    return Conflict(new { Message = error });
                }
                return BadRequest(new { Message = error });
            }

            return Ok(MapZoneToDTO(zone!));
        }

        /// <summary>
        /// Soft-delete a delivery zone (marks as inactive).
        /// </summary>
        [HttpDelete("delivery-zones/{id:int}")]
        public async Task<IActionResult> DeleteZone(int id)
        {
            var success = await _deliveryFeeService.DeleteZoneAsync(id);
            if (!success)
            {
                return NotFound();
            }

            return NoContent();
        }

        /// <summary>
        /// Update an area's fee override within a zone.
        /// </summary>
        [HttpPut("delivery-zones/{zoneId:int}/areas/{areaId:int}")]
        public async Task<ActionResult<DeliveryAreaDTO>> UpdateAreaFee(
            int zoneId,
            int areaId,
            [FromBody] AreaFeeUpdateDTO model)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            var (area, error) = await _deliveryFeeService.UpdateAreaFeeAsync(
                zoneId,
                areaId,
                model.AreaFee,
                model.AreaEstimatedDeliveryDays);

            if (error != null)
            {
                return NotFound(new { Message = error });
            }

            var zone = area!.DeliveryZone;
            return Ok(new DeliveryAreaDTO
            {
                Id = area.Id,
                Name = area.AreaName,
                AreaFee = area.AreaFee,
                AreaEstimatedDeliveryDays = area.AreaEstimatedDeliveryDays,
                EffectiveFee = area.AreaFee ?? zone.DeliveryFee,
                EffectiveDeliveryDays = area.AreaEstimatedDeliveryDays ?? zone.EstimatedDeliveryDays
            });
        }

        #endregion

        #region Delivery Configuration

        /// <summary>
        /// Get the current delivery configuration.
        /// </summary>
        [HttpGet("delivery-config")]
        public async Task<ActionResult<DeliveryConfigDTO>> GetConfig()
        {
            var config = await _deliveryFeeService.GetConfigAsync();
            return Ok(MapConfigToDTO(config));
        }

        private static DeliveryConfigDTO MapConfigToDTO(DeliveryConfig config)
        {
            var modeString = config.Mode switch
            {
                DeliveryFeeMode.GlobalFee => "GLOBAL_FEE",
                DeliveryFeeMode.GovernorateBased => "GOVERNORATE_BASED",
                DeliveryFeeMode.AreaBased => "AREA_BASED",
                _ => "GLOBAL_FEE"
            };

            return new DeliveryConfigDTO
            {
                Mode = modeString,
                GlobalFee = config.GlobalFee,
                OnNotFound = config.OnNotFound == OnNotFoundBehavior.Error ? "ERROR" : "USE_DEFAULT",
                DefaultFee = config.DefaultFee,
                DefaultEstimatedDeliveryDays = config.DefaultEstimatedDeliveryDays,
                UpdatedAt = config.UpdatedAt
            };
        }

        /// <summary>
        /// Update the delivery configuration.
        /// </summary>
        [HttpPut("delivery-config")]
        public async Task<ActionResult<DeliveryConfigDTO>> UpdateConfig([FromBody] DeliveryConfigUpdateDTO model)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            // Parse and validate mode
            DeliveryFeeMode mode;
            if (model.Mode.Equals("GLOBAL_FEE", StringComparison.OrdinalIgnoreCase))
            {
                mode = DeliveryFeeMode.GlobalFee;
            }
            else if (model.Mode.Equals("GOVERNORATE_BASED", StringComparison.OrdinalIgnoreCase))
            {
                mode = DeliveryFeeMode.GovernorateBased;
            }
            else if (model.Mode.Equals("AREA_BASED", StringComparison.OrdinalIgnoreCase))
            {
                mode = DeliveryFeeMode.AreaBased;
            }
            else
            {
                return BadRequest(new { Message = "Mode must be 'GLOBAL_FEE', 'GOVERNORATE_BASED', or 'AREA_BASED'." });
            }

            // Validate globalFee is provided when mode is GLOBAL_FEE
            if (mode == DeliveryFeeMode.GlobalFee && !model.GlobalFee.HasValue)
            {
                return BadRequest(new { Message = "GlobalFee is required when Mode is 'GLOBAL_FEE'." });
            }

            // Parse and validate onNotFound
            OnNotFoundBehavior onNotFound;
            if (model.OnNotFound.Equals("ERROR", StringComparison.OrdinalIgnoreCase))
            {
                onNotFound = OnNotFoundBehavior.Error;
            }
            else if (model.OnNotFound.Equals("USE_DEFAULT", StringComparison.OrdinalIgnoreCase))
            {
                onNotFound = OnNotFoundBehavior.UseDefault;
            }
            else
            {
                return BadRequest(new { Message = "OnNotFound must be 'ERROR' or 'USE_DEFAULT'." });
            }

            // Validate defaultFee is provided when onNotFound is USE_DEFAULT
            if (onNotFound == OnNotFoundBehavior.UseDefault && !model.DefaultFee.HasValue)
            {
                return BadRequest(new { Message = "DefaultFee is required when OnNotFound is 'USE_DEFAULT'." });
            }

            var config = await _deliveryFeeService.UpdateConfigAsync(
                mode,
                model.GlobalFee,
                onNotFound,
                model.DefaultFee,
                model.DefaultEstimatedDeliveryDays);

            _logger.LogInformation("Delivery config updated: Mode={Mode}, GlobalFee={GlobalFee}, OnNotFound={OnNotFound}",
                mode, model.GlobalFee, onNotFound);

            return Ok(MapConfigToDTO(config));
        }

        #endregion
    }
}
