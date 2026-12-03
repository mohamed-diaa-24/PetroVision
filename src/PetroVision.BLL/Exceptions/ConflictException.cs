namespace PetroVision.BLL.Exceptions;

public class ConflictException : AppException
{
    public ConflictException(string message) : base(message) { }
}
