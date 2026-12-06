namespace PetroVision.BLL.Rules;

public static class SignupRules
{
    // Requests one person may send in total: the first one plus two more after rejections.
    public const int MaxAttempts = 3;
}
