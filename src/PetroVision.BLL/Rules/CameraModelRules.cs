using PetroVision.BLL.Exceptions;

namespace PetroVision.BLL.Rules;

internal static class CameraModelRules
{
    public static void RequireEnabledModel(bool hasEnabledModel)
    {
        if (!hasEnabledModel)
            throw new BadRequestException("Select at least one detection model.");
    }
}
