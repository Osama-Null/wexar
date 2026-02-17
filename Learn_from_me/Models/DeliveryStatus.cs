namespace OvensHug.Models
{
    /// <summary>
    /// Status of a delivery assignment (operations-facing).
    /// This is separate from OrderStatus which is customer-facing.
    /// 
    /// IMPORTANT: Do NOT change existing numeric values as they are stored in the database.
    /// Only add new values at the end.
    /// </summary>
    public enum DeliveryStatus
    {
        /// <summary>
        /// Agent has been assigned to the order but hasn't accepted yet.
        /// </summary>
        Assigned = 0,

        /// <summary>
        /// Agent is en route (legacy status, kept for backwards compatibility).
        /// </summary>
        InTransit = 1,

        /// <summary>
        /// Agent has physically picked up the order from the kitchen/store.
        /// This triggers Order.Status = PickedUp.
        /// </summary>
        PickedUp = 2,

        /// <summary>
        /// Order has been delivered to the customer.
        /// This triggers Order.Status = Delivered.
        /// </summary>
        Delivered = 3,

        /// <summary>
        /// Delivery attempt failed (customer unavailable, wrong address, etc.).
        /// Requires a reason code.
        /// </summary>
        Failed = 4,

        /// <summary>
        /// Order is ready for dispatch but no agent assigned yet.
        /// Used when feature flag is enabled.
        /// </summary>
        Unassigned = 5,

        /// <summary>
        /// Agent has accepted the assignment (acknowledgment).
        /// Used when feature flag is enabled.
        /// </summary>
        Accepted = 6
    }

    /// <summary>
    /// Reason codes for failed delivery attempts.
    /// </summary>
    public enum DeliveryFailureReason
    {
        CustomerUnavailable = 0,
        WrongAddress = 1,
        CustomerRefused = 2,
        PaymentIssue = 3,
        WeatherConditions = 4,
        VehicleIssue = 5,
        Other = 99
    }
}
