using System.ComponentModel.DataAnnotations;

namespace BachpanSchool.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Username is required.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "CAPTCHA verification is required.")]
        [Display(Name = "Security Verification")]
        public string CaptchaCode { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }
}