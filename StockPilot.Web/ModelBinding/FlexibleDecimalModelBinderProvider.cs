using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StockPilot.Web.ModelBinding;

public class FlexibleDecimalModelBinderProvider : IModelBinderProvider
{
    private static readonly IModelBinder Binder = new FlexibleDecimalModelBinder();

    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var modelType = context.Metadata.ModelType;
        if (modelType == typeof(decimal) || modelType == typeof(decimal?))
        {
            return Binder;
        }

        return null;
    }
}
