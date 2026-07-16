using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StockPilot.Web.ModelBinding;

public class FlexibleDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueResult == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueResult);
        var rawValue = valueResult.FirstValue;

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }

            return Task.CompletedTask;
        }

        var normalizedValue = rawValue.Trim();
        if (TryParseDecimal(normalizedValue, out var decimalValue))
        {
            bindingContext.Result = ModelBindingResult.Success(decimalValue);
            return Task.CompletedTask;
        }

        bindingContext.ModelState.TryAddModelError(
            bindingContext.ModelName,
            "Gecerli bir sayisal deger giriniz.");

        return Task.CompletedTask;
    }

    private static bool TryParseDecimal(string value, out decimal result)
    {
        var normalized = value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);

        if (normalized.Contains(',', StringComparison.Ordinal) && normalized.Contains('.', StringComparison.Ordinal))
        {
            var lastCommaIndex = normalized.LastIndexOf(',');
            var lastDotIndex = normalized.LastIndexOf('.');

            if (lastCommaIndex > lastDotIndex)
            {
                normalized = normalized.Replace(".", string.Empty, StringComparison.Ordinal)
                    .Replace(",", ".", StringComparison.Ordinal);
            }
            else
            {
                normalized = normalized.Replace(",", string.Empty, StringComparison.Ordinal);
            }
        }
        else if (normalized.Contains(',', StringComparison.Ordinal))
        {
            normalized = normalized.Replace(",", ".", StringComparison.Ordinal);
        }

        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out result))
        {
            return true;
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out result);
    }
}
