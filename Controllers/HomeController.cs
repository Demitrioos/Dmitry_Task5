using System.Diagnostics;
using Dmitry_Task5.Models;
using Dmitry_Task5.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace Dmitry_Task5.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class HomeController : Controller
{
    // Старые демосессии хранили идентификатор под ключом "userId".
    private const string SessionKey = "accountId";
    private readonly PasswordHasher<User> hasher = new();
    private readonly AppDbContext db;

    public HomeController(AppDbContext db)
    {
        this.db = db;
    }

    [HttpGet("/")]
    [HttpGet("/login")]
    public IActionResult Login() => View();

    [HttpPost("/login")]
    public async Task<IActionResult> Login(string? email, string? password)
    {
        string address = (email ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u =>
            EF.Property<string>(u, "NormalizedEmail") == address);

        if (user == null || string.IsNullOrEmpty(password) ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            ViewBag.Error = "Incorrect email or password.";
            return View();
        }

        if (user.IsBlocked)
        {
            ViewBag.Error = "Your account is blocked.";
            return View();
        }

        user.LastLogin = DateTime.UtcNow;
        await db.SaveChangesAsync();

        HttpContext.Session.Clear();
        HttpContext.Session.SetInt32(SessionKey, user.Id);
        return Redirect("/users");
    }

    [HttpGet("/register")]
    public IActionResult Register() => View();

    [HttpPost("/register")]
    public async Task<IActionResult> Register(string name, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(password))
        {
            ViewBag.Error = "Please fill in all fields.";
            return View();
        }

        var user = new User { Name = name.Trim(), Email = email.Trim() };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException error &&
            error.SqlState == PostgresErrorCodes.UniqueViolation &&
            error.ConstraintName is "users_email_uniq" or "task_users_email_uniq")
        {
            ViewBag.Error = "This email is already registered.";
            return View();
        }

        TempData["Message"] = "Registration successful.";
        return Redirect("/login");
    }

    // Каждый защищённый запрос заново проверяет пользователя в PostgreSQL.
    private async Task<User?> CurrentUser()
    {
        int? id = HttpContext.Session.GetInt32(SessionKey);
        if (id == null)
        {
            TempData["Message"] = "Sign in to manage users.";
            return null;
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user != null && !user.IsBlocked)
            return user;

        HttpContext.Session.Clear();
        TempData["Message"] = user == null ? "Your account was deleted." : "Your account was blocked.";
        return null;
    }

    [HttpGet("/users")]
    public async Task<IActionResult> Users()
    {
        var current = await CurrentUser();
        if (current == null)
            return Redirect("/login");

        ViewBag.Current = current;
        var users = await db.Users.AsNoTracking()
            .OrderByDescending(u => u.LastLogin.HasValue)
            .ThenByDescending(u => u.LastLogin)
            .ThenBy(u => u.Name)
            .ThenBy(u => u.Id)
            .ToListAsync();

        return View(users);
    }

    [HttpPost("/confirm")]
    public async Task<IActionResult> Confirm()
    {
        var current = await CurrentUser();
        if (current == null)
            return Redirect("/login");

        await db.Users.Where(u => u.Id == current.Id)
            .ExecuteUpdateAsync(fields => fields.SetProperty(u => u.IsConfirmed, true));
        TempData["Message"] = "Email confirmed.";
        return Redirect("/users");
    }

    [HttpPost("/users")]
    public async Task<IActionResult> Update(string operation, int[] ids)
    {
        var current = await CurrentUser();
        if (current == null)
            return Redirect("/login");

        if (operation != "unverified" && ids.Length == 0)
        {
            TempData["Message"] = "Select at least one user.";
            return Redirect("/users");
        }

        // Запрос выполнится только внутри выбранной ветки switch.
        var selected = db.Users.Where(u => ids.Contains(u.Id));
        int count;
        switch (operation)
        {
            case "block":
            case "unblock":
                bool block = operation == "block";
                count = await selected.Where(u => u.IsBlocked != block)
                    .ExecuteUpdateAsync(fields => fields.SetProperty(u => u.IsBlocked, block));
                TempData["Message"] = block ? $"Users blocked: {count}." : $"Users unblocked: {count}.";
                break;
            case "delete":
                count = await selected.ExecuteDeleteAsync();
                TempData["Message"] = $"Users deleted: {count}.";
                break;
            case "unverified":
                // Эта кнопка действует на все аккаунты с неподтверждённой почтой.
                count = await db.Users.Where(u => !u.IsConfirmed).ExecuteDeleteAsync();
                TempData["Message"] = $"Unverified accounts deleted: {count}.";
                break;
            default:
                TempData["Message"] = "Choose an action.";
                return Redirect("/users");
        }

        // В выборку мог попасть и сам пользователь.
        if (await CurrentUser() == null)
            return Redirect("/login");

        return Redirect("/users");
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        if (await CurrentUser() != null)
            TempData["Message"] = "You signed out.";
        HttpContext.Session.Clear();
        return Redirect("/login");
    }

    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id });
}
