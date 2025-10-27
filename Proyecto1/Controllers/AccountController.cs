using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Proyecto1.Models;
using Proyecto1.Services;

namespace Proyecto1.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly IDocenteAuthService _authService;
    private readonly ILogger<AccountController> _logger;
    private readonly IConfiguration _configuration;

    public AccountController(
        IDocenteAuthService authService,
        ILogger<AccountController> logger,
        IConfiguration configuration)
    {
        _authService = authService;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl ?? Url.Action("Index", "Home");
        return View(new LoginViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        returnUrl ??= Url.Action("Index", "Home");
        var isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage
                             ?? "Los datos ingresados no son válidos.";

            if (isAjax)
            {
                return Json(new { success = false, message = firstError });
            }

            ViewBag.LoginError = firstError;
            ViewData["ReturnUrl"] = returnUrl;
            return View(model);
        }

        var userName = (model.UserName ?? string.Empty).Trim();
        model.UserName = userName;

        var result = await _authService.SignInAsync(userName, model.Password);

        if (result.Succeeded)
        {
            await IssueAuthCookieAsync(result.Docente!, model.RememberMe);

            if (isAjax)
            {
                return Json(new { success = true, redirectUrl = returnUrl });
            }

            return LocalRedirect(returnUrl);
        }

        var message = string.IsNullOrWhiteSpace(result.Message)
            ? "Usuario o contraseña incorrectos."
            : result.Message;

        if (result.IsLockedOut)
        {
            _logger.LogWarning("La cuenta del docente {UserName} está bloqueada temporalmente.", model.UserName);
        }
        else
        {
            _logger.LogWarning("Intento de autenticación fallido para docente {UserName}.", model.UserName);
        }

        if (isAjax)
        {
            return Json(new { success = false, message });
        }

        ViewBag.LoginError = message;
        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login", "Account");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task IssueAuthCookieAsync(Docente docente, bool rememberMe)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, docente.Id.ToString()),
            new Claim(ClaimTypes.Name, docente.UserName),
            new Claim(ClaimTypes.Email, docente.Email ?? string.Empty)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        var authOptions = _configuration.GetSection("AuthenticationOptions");
        var sessionTimeout = authOptions.GetValue<double?>("SessionTimeoutMinutes") ?? 60;
        var expiresUtc = DateTimeOffset.UtcNow.AddMinutes(sessionTimeout);

        var properties = new AuthenticationProperties
        {
            IsPersistent = rememberMe,
            ExpiresUtc = expiresUtc
        };

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, properties);
    }
}
