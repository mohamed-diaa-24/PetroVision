using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.DTOs;

namespace PetroVision.API.IntegrationTests.Unit;

// The data-annotation rules the API applies to POST /api/Auth/signup (ASP.NET returns them as a 400).
public sealed class SignupRequestValidationTests
{
    private static SignupRequestDto Valid() => new()
    {
        FullName = "New Agent",
        EmployeeCode = "EMP-1001",
        Email = "new.agent@petrovision.test",
        Password = "Str0ngPass",
        DepartmentId = 1
    };

    private static string[] InvalidMembers(SignupRequestDto dto)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true);
        return results.SelectMany(r => r.MemberNames).ToArray();
    }

    [Fact]
    public void A_complete_request_is_valid() => Assert.Empty(InvalidMembers(Valid()));

    [Theory]
    [InlineData("1001")]
    [InlineData("EMP-1001")]
    [InlineData("emp_7.a")]
    [InlineData(" 4710 ")]   // the service trims it
    public void Employee_code_accepts_letters_digits_and_separators(string code)
    {
        var dto = Valid();
        dto.EmployeeCode = code;
        Assert.False(InvalidMembers(dto).Contains(nameof(SignupRequestDto.EmployeeCode)));
    }

    [Theory]
    [InlineData("emp@1001")]   // would be treated as an email at login
    [InlineData("EMP 1001")]
    [InlineData("-1001")]
    [InlineData("كود")]
    public void Employee_code_rejects_other_characters(string code)
    {
        var dto = Valid();
        dto.EmployeeCode = code;
        Assert.Contains(nameof(SignupRequestDto.EmployeeCode), InvalidMembers(dto));
    }

    [Fact]
    public void Email_longer_than_the_column_is_rejected()
    {
        var dto = Valid();
        dto.Email = new string('a', 140) + "@example.com";   // 152 characters
        Assert.Contains(nameof(SignupRequestDto.Email), InvalidMembers(dto));
    }
}
