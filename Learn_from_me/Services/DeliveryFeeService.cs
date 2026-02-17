using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    /// <summary>
    /// Result of a delivery fee calculation.
    /// </summary>
    public class DeliveryFeeResult
    {
        public bool Success { get; set; }
        public decimal DeliveryFee { get; set; }
        public int EstimatedDeliveryDays { get; set; }
        public DeliveryFeeMode Mode { get; set; }
        public int? MatchedZoneId { get; set; }
        public string? ErrorCode { get; set; }
        public string? ErrorMessage { get; set; }
        public string? Governorate { get; set; }
        public string? Area { get; set; }

        public static DeliveryFeeResult Ok(decimal fee, int days, DeliveryFeeMode mode, int? zoneId = null)
            => new()
            {
                Success = true,
                DeliveryFee = Math.Round(fee, 3),
                EstimatedDeliveryDays = days,
                Mode = mode,
                MatchedZoneId = zoneId
            };

        public static DeliveryFeeResult NotFound(string governorate, string area)
            => new()
            {
                Success = false,
                ErrorCode = "DELIVERY_AREA_NOT_FOUND",
                ErrorMessage = $"No delivery zone configured for governorate={governorate} area={area}",
                Governorate = governorate,
                Area = area
            };

        public static DeliveryFeeResult InvalidGovernorate(string governorate)
            => new()
            {
                Success = false,
                ErrorCode = "INVALID_GOVERNORATE",
                ErrorMessage = $"'{governorate}' is not a valid Kuwait governorate. Valid values: {string.Join(", ", KuwaitGovernorates.CanonicalNames)}",
                Governorate = governorate
            };
    }

    /// <summary>
    /// Service for calculating delivery fees based on configured zones and mode.
    /// </summary>
    public interface IDeliveryFeeService
    {
        /// <summary>
        /// Calculate the delivery fee for a given address.
        /// </summary>
        Task<DeliveryFeeResult> CalculateFeeAsync(string governorate, string area);

        /// <summary>
        /// Get all active delivery zones.
        /// </summary>
        Task<List<DeliveryZone>> GetActiveZonesAsync();

        /// <summary>
        /// Get all zones (including inactive) for admin.
        /// </summary>
        Task<List<DeliveryZone>> GetAllZonesAsync(int? page = null, int? pageSize = null);

        /// <summary>
        /// Get a zone by ID.
        /// </summary>
        Task<DeliveryZone?> GetZoneByIdAsync(int id);

        /// <summary>
        /// Get the current delivery configuration.
        /// </summary>
        Task<DeliveryConfig> GetConfigAsync();

        /// <summary>
        /// Update the delivery configuration.
        /// </summary>
        Task<DeliveryConfig> UpdateConfigAsync(DeliveryFeeMode mode, decimal? globalFee, OnNotFoundBehavior onNotFound, decimal? defaultFee, int defaultDays);

        /// <summary>
        /// Create a new delivery zone.
        /// </summary>
        Task<(DeliveryZone? Zone, string? Error)> CreateZoneAsync(string governorate, List<string> areas, decimal fee, int days);

        /// <summary>
        /// Update an existing delivery zone.
        /// </summary>
        Task<(DeliveryZone? Zone, string? Error)> UpdateZoneAsync(int id, string governorate, List<string> areas, decimal fee, int days, bool? isActive = null);

        /// <summary>
        /// Soft-delete a delivery zone (mark as inactive).
        /// </summary>
        Task<bool> DeleteZoneAsync(int id);

        /// <summary>
        /// Update an area's fee override within a zone.
        /// </summary>
        Task<(DeliveryZoneArea? Area, string? Error)> UpdateAreaFeeAsync(int zoneId, int areaId, decimal? areaFee, int? areaEstimatedDeliveryDays);
    }

    public class DeliveryFeeService : IDeliveryFeeService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<DeliveryFeeService> _logger;

        public DeliveryFeeService(ApplicationDbContext db, ILogger<DeliveryFeeService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<DeliveryFeeResult> CalculateFeeAsync(string governorate, string area)
        {
            if (!KuwaitGovernorates.TryGetCanonical(governorate, out var canonicalGov))
            {
                return DeliveryFeeResult.InvalidGovernorate(governorate);
            }

            var config = await GetConfigAsync();

            // GLOBAL_FEE mode: return configured global fee
            if (config.Mode == DeliveryFeeMode.GlobalFee)
            {
                return DeliveryFeeResult.Ok(
                    config.GlobalFee,
                    config.DefaultEstimatedDeliveryDays,
                    DeliveryFeeMode.GlobalFee);
            }

            // GOVERNORATE_BASED mode: find zone by governorate only
            if (config.Mode == DeliveryFeeMode.GovernorateBased)
            {
                var zone = await _db.DeliveryZones
                    .Where(z => z.IsActive && z.Governorate == canonicalGov)
                    .FirstOrDefaultAsync();

                if (zone != null)
                {
                    return DeliveryFeeResult.Ok(
                        zone.DeliveryFee,
                        zone.EstimatedDeliveryDays,
                        DeliveryFeeMode.GovernorateBased,
                        zone.Id);
                }

                // No zone for this governorate
                if (config.OnNotFound == OnNotFoundBehavior.UseDefault)
                {
                    return DeliveryFeeResult.Ok(
                        config.DefaultFee,
                        config.DefaultEstimatedDeliveryDays,
                        DeliveryFeeMode.GovernorateBased);
                }

                return DeliveryFeeResult.NotFound(canonicalGov, area);
            }

            // AREA_BASED mode: find matching area with optional fee override
            var normalizedArea = area.Trim().ToLowerInvariant();

            var matchedArea = await _db.DeliveryZoneAreas
                .Where(a => a.DeliveryZone.IsActive &&
                            a.DeliveryZone.Governorate == canonicalGov &&
                            a.AreaNameNormalized == normalizedArea)
                .Include(a => a.DeliveryZone)
                .FirstOrDefaultAsync();

            if (matchedArea != null)
            {
                // Use area-specific fee if set, otherwise use zone fee
                var fee = matchedArea.AreaFee ?? matchedArea.DeliveryZone.DeliveryFee;
                var days = matchedArea.AreaEstimatedDeliveryDays ?? matchedArea.DeliveryZone.EstimatedDeliveryDays;

                return DeliveryFeeResult.Ok(
                    fee,
                    days,
                    DeliveryFeeMode.AreaBased,
                    matchedArea.DeliveryZoneId);
            }

            // No match found
            if (config.OnNotFound == OnNotFoundBehavior.UseDefault)
            {
                return DeliveryFeeResult.Ok(
                    config.DefaultFee,
                    config.DefaultEstimatedDeliveryDays,
                    DeliveryFeeMode.AreaBased);
            }

            return DeliveryFeeResult.NotFound(canonicalGov, area);
        }

        public async Task<List<DeliveryZone>> GetActiveZonesAsync()
        {
            return await _db.DeliveryZones
                .Where(z => z.IsActive)
                .Include(z => z.Areas)
                .OrderBy(z => z.Governorate)
                .ThenBy(z => z.Id)
                .ToListAsync();
        }

        public async Task<List<DeliveryZone>> GetAllZonesAsync(int? page = null, int? pageSize = null)
        {
            var query = _db.DeliveryZones
                .Include(z => z.Areas)
                .OrderBy(z => z.Governorate)
                .ThenBy(z => z.Id);

            if (page.HasValue && pageSize.HasValue && page > 0 && pageSize > 0)
            {
                return await query
                    .Skip((page.Value - 1) * pageSize.Value)
                    .Take(pageSize.Value)
                    .ToListAsync();
            }

            return await query.ToListAsync();
        }

        public async Task<DeliveryZone?> GetZoneByIdAsync(int id)
        {
            return await _db.DeliveryZones
                .Include(z => z.Areas)
                .FirstOrDefaultAsync(z => z.Id == id);
        }

        public async Task<DeliveryConfig> GetConfigAsync()
        {
            var config = await _db.DeliveryConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (config == null)
            {
                config = new DeliveryConfig
                {
                    Mode = DeliveryFeeMode.GlobalFee,
                    GlobalFee = 1.500m,
                    OnNotFound = OnNotFoundBehavior.Error,
                    DefaultFee = 2.000m,
                    DefaultEstimatedDeliveryDays = 1
                };
                _db.DeliveryConfigs.Add(config);
                await _db.SaveChangesAsync();
            }
            return config;
        }

        public async Task<DeliveryConfig> UpdateConfigAsync(
            DeliveryFeeMode mode,
            decimal? globalFee,
            OnNotFoundBehavior onNotFound,
            decimal? defaultFee,
            int defaultDays)
        {
            var config = await GetConfigAsync();

            config.Mode = mode;
            config.GlobalFee = Math.Round(globalFee ?? config.GlobalFee, 3);
            config.OnNotFound = onNotFound;
            config.DefaultFee = Math.Round(defaultFee ?? config.DefaultFee, 3);
            config.DefaultEstimatedDeliveryDays = defaultDays;
            config.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            return config;
        }

        public async Task<(DeliveryZone? Zone, string? Error)> CreateZoneAsync(
            string governorate,
            List<string> areas,
            decimal fee,
            int days)
        {
            if (!KuwaitGovernorates.TryGetCanonical(governorate, out var canonicalGov))
            {
                return (null, $"'{governorate}' is not a valid Kuwait governorate.");
            }

            // Check for duplicate (governorate, area) combinations
            var normalizedAreas = areas
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();

            if (normalizedAreas.Count > 0)
            {
                var conflicts = await _db.DeliveryZoneAreas
                    .Where(a => a.DeliveryZone.IsActive &&
                                a.DeliveryZone.Governorate == canonicalGov &&
                                normalizedAreas.Contains(a.AreaNameNormalized))
                    .Select(a => a.AreaName)
                    .ToListAsync();

                if (conflicts.Count > 0)
                {
                    return (null, $"Area(s) already exist in another zone: {string.Join(", ", conflicts)}");
                }
            }

            var zone = new DeliveryZone
            {
                Governorate = canonicalGov,
                DeliveryFee = Math.Round(fee, 3),
                EstimatedDeliveryDays = days,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            foreach (var area in areas.Where(a => !string.IsNullOrWhiteSpace(a)))
            {
                zone.Areas.Add(new DeliveryZoneArea
                {
                    AreaName = area.Trim(),
                    AreaNameNormalized = area.Trim().ToLowerInvariant()
                });
            }

            _db.DeliveryZones.Add(zone);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Created delivery zone {ZoneId} for {Governorate} with {AreaCount} areas",
                zone.Id, canonicalGov, zone.Areas.Count);

            return (zone, null);
        }

        public async Task<(DeliveryZone? Zone, string? Error)> UpdateZoneAsync(
            int id,
            string governorate,
            List<string> areas,
            decimal fee,
            int days,
            bool? isActive = null)
        {
            var zone = await _db.DeliveryZones
                .Include(z => z.Areas)
                .FirstOrDefaultAsync(z => z.Id == id);

            if (zone == null)
            {
                return (null, "Zone not found.");
            }

            if (!KuwaitGovernorates.TryGetCanonical(governorate, out var canonicalGov))
            {
                return (null, $"'{governorate}' is not a valid Kuwait governorate.");
            }

            // Check for duplicate (governorate, area) combinations (excluding this zone)
            var normalizedAreas = areas
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();

            if (normalizedAreas.Count > 0)
            {
                var conflicts = await _db.DeliveryZoneAreas
                    .Where(a => a.DeliveryZone.IsActive &&
                                a.DeliveryZoneId != id &&
                                a.DeliveryZone.Governorate == canonicalGov &&
                                normalizedAreas.Contains(a.AreaNameNormalized))
                    .Select(a => a.AreaName)
                    .ToListAsync();

                if (conflicts.Count > 0)
                {
                    return (null, $"Area(s) already exist in another zone: {string.Join(", ", conflicts)}");
                }
            }

            // Update zone
            zone.Governorate = canonicalGov;
            zone.DeliveryFee = Math.Round(fee, 3);
            zone.EstimatedDeliveryDays = days;
            zone.UpdatedAt = DateTime.UtcNow;

            // Update IsActive if provided
            if (isActive.HasValue)
            {
                zone.IsActive = isActive.Value;
            }

            // Replace areas
            _db.DeliveryZoneAreas.RemoveRange(zone.Areas);
            zone.Areas.Clear();

            foreach (var area in areas.Where(a => !string.IsNullOrWhiteSpace(a)))
            {
                zone.Areas.Add(new DeliveryZoneArea
                {
                    DeliveryZoneId = zone.Id,
                    AreaName = area.Trim(),
                    AreaNameNormalized = area.Trim().ToLowerInvariant()
                });
            }

            await _db.SaveChangesAsync();

            _logger.LogInformation("Updated delivery zone {ZoneId} for {Governorate}, IsActive={IsActive}",
                zone.Id, canonicalGov, zone.IsActive);

            return (zone, null);
        }

        public async Task<bool> DeleteZoneAsync(int id)
        {
            var zone = await _db.DeliveryZones.FindAsync(id);
            if (zone == null)
            {
                return false;
            }

            zone.IsActive = false;
            zone.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            _logger.LogInformation("Soft-deleted delivery zone {ZoneId}", id);
            return true;
        }

        public async Task<(DeliveryZoneArea? Area, string? Error)> UpdateAreaFeeAsync(
            int zoneId,
            int areaId,
            decimal? areaFee,
            int? areaEstimatedDeliveryDays)
        {
            var area = await _db.DeliveryZoneAreas
                .Include(a => a.DeliveryZone)
                .FirstOrDefaultAsync(a => a.Id == areaId && a.DeliveryZoneId == zoneId);

            if (area == null)
            {
                return (null, "Area not found in this zone.");
            }

            area.AreaFee = areaFee.HasValue ? Math.Round(areaFee.Value, 3) : null;
            area.AreaEstimatedDeliveryDays = areaEstimatedDeliveryDays;

            area.DeliveryZone.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            _logger.LogInformation("Updated area {AreaId} fee override in zone {ZoneId}: Fee={Fee}, Days={Days}",
                areaId, zoneId, areaFee, areaEstimatedDeliveryDays);

            return (area, null);
        }
    }
}
