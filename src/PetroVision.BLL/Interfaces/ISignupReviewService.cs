using PetroVision.BLL.DTOs;

namespace PetroVision.BLL.Interfaces;

// The owner reviews incoming requests. Managers review agent requests routed to their own department.
public interface ISignupReviewService
{
    Task<List<SignupRequestItemDto>> GetPendingAsync();
    Task<SignupRequestItemDto> GetByIdAsync(int userId);
    Task<SignupRequestItemDto> ApproveAsync(int userId, ApproveSignupDto assignment);
    Task<SignupRequestItemDto> RouteAsync(int userId, int departmentId);
    Task<SignupRequestItemDto> RejectAsync(int userId, string reason);
}
