using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    /// <summary>
    /// Service for validating option selections against product requirements.
    /// Ensures all required OptionGroups have exactly one selected option.
    /// </summary>
    public class OptionValidationService
    {
        private readonly ApplicationDbContext _db;

        public OptionValidationService(ApplicationDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Validates that the selected options are valid for the given product.
        /// </summary>
        /// <param name="productId">The product ID</param>
        /// <param name="selectedOptionIds">List of selected option IDs</param>
        /// <returns>Validation result with success status and error message if any</returns>
        public async Task<OptionValidationResult> ValidateOptionsAsync(int productId, IReadOnlyCollection<int> selectedOptionIds)
        {
            var product = await _db.Products
                .Include(p => p.OptionGroups)
                    .ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
            {
                return OptionValidationResult.Failure($"Product with ID {productId} not found.");
            }

            if (!product.InStock)
            {
                return OptionValidationResult.Failure($"Product '{product.Name}' is out of stock.");
            }

            // Validate product has at least one option group with priced options
            var hasValidOptions = product.OptionGroups
                .Any(g => g.Options.Any(o => o.Price > 0));
            if (!hasValidOptions)
            {
                return OptionValidationResult.Failure(
                    $"Product '{product.Name}' has no available pricing options.");
            }

            var selectedIds = selectedOptionIds.Distinct().ToList();

            // Build a set of all valid option IDs for this product
            var allProductOptionIds = product.OptionGroups
                .SelectMany(g => g.Options)
                .Select(o => o.Id)
                .ToHashSet();

            // 1) Ensure all selected options belong to this product
            foreach (var optionId in selectedIds)
            {
                if (!allProductOptionIds.Contains(optionId))
                {
                    return OptionValidationResult.Failure(
                        $"Option ID {optionId} does not belong to product '{product.Name}'.");
                }
            }

            // 2) For each required group, ensure exactly one option is selected
            foreach (var group in product.OptionGroups.Where(g => g.IsRequired))
            {
                var optionsInGroup = group.Options.Select(o => o.Id).ToHashSet();
                var selectedInGroup = selectedIds.Where(id => optionsInGroup.Contains(id)).ToList();

                if (selectedInGroup.Count == 0)
                {
                    return OptionValidationResult.Failure(
                        $"Option group '{group.Name}' is required. Please select an option.");
                }

                if (selectedInGroup.Count > 1)
                {
                    return OptionValidationResult.Failure(
                        $"Only one option may be selected for '{group.Name}'.");
                }
            }

            // 3) For non-required groups, allow at most one selection (or make this configurable)
            foreach (var group in product.OptionGroups.Where(g => !g.IsRequired))
            {
                var optionsInGroup = group.Options.Select(o => o.Id).ToHashSet();
                var selectedInGroup = selectedIds.Where(id => optionsInGroup.Contains(id)).ToList();

                if (selectedInGroup.Count > 1)
                {
                    return OptionValidationResult.Failure(
                        $"Only one option may be selected for '{group.Name}'.");
                }
            }

            // Calculate total price from selected options
            var totalPrice = product.OptionGroups
                .SelectMany(g => g.Options)
                .Where(o => selectedIds.Contains(o.Id))
                .Sum(o => o.Price);

            // Validate that product cost is greater than zero
            // This prevents fraud/exploitation - delivery fee alone should not constitute a valid order
            if (totalPrice <= 0)
            {
                return OptionValidationResult.Failure(
                    $"Product '{product.Name}' must have selected options with a total price greater than 0 KWD.");
            }

            return OptionValidationResult.Success(product, totalPrice);
        }

        /// <summary>
        /// Loads options by their IDs with their OptionGroups for price calculation.
        /// </summary>
        public async Task<List<Option>> GetOptionsByIdsAsync(IEnumerable<int> optionIds)
        {
            return await _db.Options
                .Include(o => o.OptionGroup)
                .Where(o => optionIds.Contains(o.Id))
                .ToListAsync();
        }
    }

    /// <summary>
    /// Result of option validation.
    /// </summary>
    public class OptionValidationResult
    {
        public bool IsValid { get; private set; }
        public string? ErrorMessage { get; private set; }
        public Product? Product { get; private set; }
        public decimal TotalPrice { get; private set; }

        private OptionValidationResult() { }

        public static OptionValidationResult Success(Product product, decimal totalPrice)
        {
            return new OptionValidationResult
            {
                IsValid = true,
                Product = product,
                TotalPrice = totalPrice
            };
        }

        public static OptionValidationResult Failure(string errorMessage)
        {
            return new OptionValidationResult
            {
                IsValid = false,
                ErrorMessage = errorMessage
            };
        }
    }
}
