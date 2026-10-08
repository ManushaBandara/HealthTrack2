
using HealthTrack.Data;
using HealthTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HealthTrack.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context,
        ILogger<AccountController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _context = context;
        _logger = logger;
    }



    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        return View();
    }


    // POST: /Account/Login
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        string email,
        string password,
        bool rememberMe = false,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            ModelState.AddModelError(
                string.Empty,
                "Email and password are required.");

            return View();
        }

        email = email.Trim();

        var result = await _signInManager.PasswordSignInAsync(
            email,
            password,
            rememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation(
                "User {Email} logged in successfully.",
                email);

            // Only redirect to local URLs.
            // This prevents open redirect attacks.
            if (!string.IsNullOrWhiteSpace(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(
                "Index",
                "Dashboard");
        }

        if (result.IsLockedOut)
        {
            _logger.LogWarning(
                "User account {Email} is locked out.",
                email);

            ModelState.AddModelError(
                string.Empty,
                "Your account has been temporarily locked. Please try again later.");

            return View();
        }

        if (result.IsNotAllowed)
        {
            ModelState.AddModelError(
                string.Empty,
                "You are not currently allowed to sign in.");

            return View();
        }

        ModelState.AddModelError(
            string.Empty,
            "Invalid email or password.");

        return View();
    }



    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }


    // POST: /Account/Register
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        RegisterViewModel model)
    {

        if (!ModelState.IsValid)
        {
            return View(model);
        }



        model.FullName = model.FullName.Trim();
        model.Email = model.Email.Trim();


     

        var existingUser =
            await _userManager.FindByEmailAsync(model.Email);

        if (existingUser != null)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "An account with this email address already exists.");

            return View(model);
        }


   

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            FullName = model.FullName,
            CreatedAt = DateTime.UtcNow
        };

        var createResult =
            await _userManager.CreateAsync(
                user,
                model.Password);

        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(model);
        }


     
     

        var roleResult =
            await _userManager.AddToRoleAsync(
                user,
                "Client");

        if (!roleResult.Succeeded)
        {
            _logger.LogError(
                "Failed to assign Client role to {Email}.",
                model.Email);

            // Remove the user if role creation failed.
            await _userManager.DeleteAsync(user);

            foreach (var error in roleResult.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(model);
        }


 

        var clientProfile = new ClientProfile
        {
            UserId = user.Id
        };

        _context.ClientProfiles.Add(clientProfile);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to create ClientProfile for {Email}.",
                model.Email);

            // Roll back user creation.
            await _userManager.DeleteAsync(user);

            ModelState.AddModelError(
                string.Empty,
                "We could not complete your registration. Please try again.");

            return View(model);
        }


  

        await _signInManager.SignInAsync(
            user,
            isPersistent: false);

        _logger.LogInformation(
            "New client account created for {Email}.",
            model.Email);




        return RedirectToAction(
            "Index",
            "Dashboard");
    }



    // POST: /Account/Logout
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var email = User.Identity?.Name;

        await _signInManager.SignOutAsync();

        _logger.LogInformation(
            "User {Email} logged out.",
            email);

        return RedirectToAction(nameof(Login));
    }


  

    // GET: /Account/AccessDenied
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
