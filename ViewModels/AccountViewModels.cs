using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace Nexus.ViewModels;

public class RegisterVm
{
    [Required(ErrorMessage = "Choose a username.")]
    [StringLength(30, MinimumLength = 4, ErrorMessage = "Username must be 4 to 30 characters.")]
    [RegularExpression(@"^[A-Za-z0-9_]+$", ErrorMessage = "Username can use letters, numbers and _ only.")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(100)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Choose a password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password needs at least one letter and one number.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Confirm your password.")]
    [Compare("Password", ErrorMessage = "The two passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "Name must be 3 to 80 characters.")]
    [RegularExpression(@"^[A-Za-z .'-]+$", ErrorMessage = "Name can use letters only.")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter your phone number.")]
    [RegularExpression(@"^(\+92|0)3\d{2}-?\d{7}$", ErrorMessage = "Use a mobile number like 0300-1234567.")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Choose a customer type.")]
    [RegularExpression("^(Individual|Corporate)$", ErrorMessage = "Choose Individual or Corporate.")]
    public string CustomerType { get; set; } = "Individual";

    [StringLength(100)]
    public string? CompanyName { get; set; }

    [Required(ErrorMessage = "Choose a city.")]
    public int? CityId { get; set; }

    [Required(ErrorMessage = "Enter your address.")]
    [StringLength(200, MinimumLength = 8, ErrorMessage = "Address must be 8 to 200 characters.")]
    public string Address { get; set; } = "";

    [ValidateNever]
    public IEnumerable<SelectListItem>? Cities { get; set; }
}