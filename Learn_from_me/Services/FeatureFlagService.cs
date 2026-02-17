namespace OvensHug.Services
{
    /// <summary>
    /// Simple feature flag service for staged rollout of new features.
    /// Reads flags from configuration (appsettings.json or environment variables).
    /// </summary>
    public interface IFeatureFlagService
    {
        /// <summary>
        /// Check if a feature is enabled.
        /// </summary>
        bool IsEnabled(string featureName);

        /// <summary>
        /// Check if a feature is enabled for a specific user/context.
        /// Allows for gradual rollout to specific users.
        /// </summary>
        bool IsEnabledForUser(string featureName, string? userId);
    }

    /// <summary>
    /// Known feature flags for the dual-field delivery system.
    /// </summary>
    public static class FeatureFlags
    {
        /// <summary>
        /// Enables the new delivery lifecycle with extended statuses
        /// (Accepted, Failed) and new endpoints.
        /// </summary>
        public const string DeliveryLifecycleV2 = "DeliveryLifecycleV2";

        /// <summary>
        /// Enables webhook publishing for delivery lifecycle events.
        /// </summary>
        public const string DeliveryWebhooks = "DeliveryWebhooks";

        /// <summary>
        /// Enables the acceptance flow where agents must explicitly accept assignments.
        /// </summary>
        public const string DeliveryAcceptanceRequired = "DeliveryAcceptanceRequired";
    }

    public class FeatureFlagService : IFeatureFlagService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<FeatureFlagService> _logger;

        public FeatureFlagService(IConfiguration configuration, ILogger<FeatureFlagService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public bool IsEnabled(string featureName)
        {
            var key = $"FeatureFlags:{featureName}";
            var value = _configuration[key];

            if (string.IsNullOrEmpty(value))
            {
                _logger.LogDebug("Feature flag {FeatureName} not configured, defaulting to false", featureName);
                return false;
            }

            if (bool.TryParse(value, out var enabled))
            {
                return enabled;
            }

            _logger.LogWarning("Feature flag {FeatureName} has invalid value '{Value}', defaulting to false", featureName, value);
            return false;
        }

        public bool IsEnabledForUser(string featureName, string? userId)
        {
            // First check if globally enabled
            if (!IsEnabled(featureName))
            {
                return false;
            }

            // Check if there's a user-specific override
            if (!string.IsNullOrEmpty(userId))
            {
                var userListKey = $"FeatureFlags:{featureName}:EnabledUsers";
                var userList = _configuration.GetSection(userListKey).Get<string[]>();

                if (userList != null && userList.Length > 0)
                {
                    // If user list is specified, only those users get the feature
                    return userList.Contains(userId);
                }
            }

            // No user restriction, feature is globally enabled
            return true;
        }
    }
}
