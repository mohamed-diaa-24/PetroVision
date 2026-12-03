using System.Globalization;

namespace PetroVision.API.Extensions;

public static class CultureExtensions
{
    // Numbers in form fields (e.g. confidence=0.82 from the AI service) are parsed with the current
    // culture; pin it so a machine with another number format does not reject or misread them.
    public static WebApplicationBuilder UseInvariantCulture(this WebApplicationBuilder builder)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        return builder;
    }
}
