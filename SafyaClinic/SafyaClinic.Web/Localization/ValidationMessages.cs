using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace SafyaClinic.Web.Localization;

/// <summary>
/// M7b: the messages MVC shows when a typed value can't be read (a word in a number field, an empty required
/// value) come from the translations, so they follow the language. They're read on each request, in the language
/// of that request. Also used for the browser's own number check (data-val-number).
/// </summary>
public sealed class ValidationMessages : IConfigureOptions<MvcOptions>
{
    private readonly IStringLocalizerFactory _factory;

    public ValidationMessages(IStringLocalizerFactory factory) => _factory = factory;

    public void Configure(MvcOptions options)
    {
        var t = _factory.Create(typeof(SharedResource));
        var m = options.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((value, _) => t["The value '{0}' is not valid.", value]);
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(value => t["The value '{0}' is not valid.", value]);
        m.SetValueIsInvalidAccessor(value => t["The value '{0}' is not valid.", value]);
        m.SetUnknownValueIsInvalidAccessor(_ => t["The value is not valid."]);
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => t["The value is not valid."]);
        m.SetValueMustBeANumberAccessor(_ => t["Enter a number."]);
        m.SetNonPropertyValueMustBeANumberAccessor(() => t["Enter a number."]);
        m.SetValueMustNotBeNullAccessor(_ => t["A value is required."]);
        m.SetMissingBindRequiredValueAccessor(_ => t["A value is required."]);
        m.SetMissingKeyOrValueAccessor(() => t["A value is required."]);
        m.SetMissingRequestBodyRequiredValueAccessor(() => t["A value is required."]);
    }
}
