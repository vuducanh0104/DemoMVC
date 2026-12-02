using Microsoft.AspNetCore.Identity;

namespace DemoMVC.Models;

public class ApplicationUser : IdentityUser
{
    public string? StudentCode { get; set; }

    public Student? Student { get; set; }
}
