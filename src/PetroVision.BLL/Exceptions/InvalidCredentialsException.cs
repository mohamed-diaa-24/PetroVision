namespace PetroVision.BLL.Exceptions;

public class InvalidCredentialsException : AppException
{
    public InvalidCredentialsException(string message = "Incorrect employee ID/email or password.") : base(message) { }
}
