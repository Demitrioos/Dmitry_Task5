using System.Diagnostics;
using System.Text.Json;
using Dmitry_Task5.Models;
using Dmitry_Task5.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Dmitry_Task5.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class HomeController : Controller
{
    private readonly PasswordHasher<User> hasher = new();
    private readonly AppDbContext db;

    public HomeController(AppDbContext db)
    {
        this.db = db;
    }

    // Временные данные изолированы по браузерам. Позже заменим эти методы на работу с БД.
    private List<User> LoadUsers()
    {
        string? json = HttpContext.Session.GetString("users");
        if (json != null)
            return JsonSerializer.Deserialize<List<User>>(json)!;

        var users = new List<User>
        {
            new() { Id = 1, Name = "Alex Morgan", Email = "demo@example.com", IsConfirmed = true },
            new() { Id = 2, Name = "Eva Kim", Email = "eva@example.com" },
            new() { Id = 3, Name = "Max Lee", Email = "max@example.com", IsBlocked = true }
        };
        foreach (var user in users)
            user.PasswordHash = hasher.HashPassword(user, "demo");

        SaveUsers(users);
        return users;
    }

    private void SaveUsers(List<User> users)
    {
        HttpContext.Session.SetString("users", JsonSerializer.Serialize(users));
    }

    [HttpGet("/")]
    [HttpGet("/login")]
    //public IActionResult Login() => View();
    public async Task<IActionResult> Login()
    {
        long userCount = await db.Database
            .SqlQueryRaw<long>(
                "SELECT COUNT(*) AS \"Value\" FROM task_users")
            .SingleAsync();

        ViewBag.UserCount = userCount;

        return View();
    }

    [HttpPost("/login")]
    public IActionResult Login(string? email, string? password)
    {
        var users = LoadUsers();
        var user = users.Find(u => u.Email.Equals(email?.Trim(), StringComparison.OrdinalIgnoreCase));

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
        SaveUsers(users);
        HttpContext.Session.SetInt32("userId", user.Id);
        return Redirect("/users");
    }

    [HttpGet("/register")]
    public IActionResult Register() => View();

    [HttpPost("/register")]
    public IActionResult Register(string? name, string? email, string? password)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) ||
            !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email.Trim()) ||
            string.IsNullOrEmpty(password))
        {
            ViewBag.Error = "Enter your name, a valid email and a password.";
            return View();
        }

        var users = LoadUsers();
        // Только для макета. В финальной версии уникальность гарантирует индекс БД.
        if (users.Any(u => u.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            ViewBag.Error = "This email is already registered.";
            return View();
        }

        var user = new User
        {
            Id = users.Count == 0 ? 1 : users.Max(u => u.Id) + 1,
            Name = name.Trim(),
            Email = email.Trim()
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        users.Add(user);
        SaveUsers(users);
        TempData["Message"] = "Account created. Sign in to confirm your email.";
        return Redirect("/login");
    }

    private User? CurrentUser(List<User> users)
    {
        var user = users.Find(u => u.Id == HttpContext.Session.GetInt32("userId"));
        if (user != null && !user.IsBlocked)
            return user;

        HttpContext.Session.Remove("userId");
        TempData["Message"] = "Sign in to manage users.";
        return null;
    }

    [HttpGet("/users")]
    public IActionResult Users()
    {
        var users = LoadUsers();
        var current = CurrentUser(users);
        if (current == null)
            return Redirect("/login");

        ViewBag.Current = current;
        return View(users.OrderByDescending(u => u.LastLogin).ThenBy(u => u.Name).ToList());
    }

    [HttpPost("/confirm")]
    public IActionResult Confirm()
    {
        var users = LoadUsers();
        var current = CurrentUser(users);
        if (current == null)
            return Redirect("/login");

        current.IsConfirmed = true;
        SaveUsers(users);
        TempData["Message"] = "Email confirmed.";
        return Redirect("/users");
    }

    [HttpPost("/users")]
    public IActionResult Update(string operation, int[] ids)
    {
        var users = LoadUsers();
        var current = CurrentUser(users);
        if (current == null)
            return Redirect("/login");

        var selected = users.Where(u => ids.Contains(u.Id)).ToList();
        switch (operation)
        {
            case "block":
            case "unblock":
                foreach (var user in selected)
                    user.IsBlocked = operation == "block";
                TempData["Message"] = operation == "block" ? "Users blocked." : "Users unblocked.";
                break;
            case "delete":
                users.RemoveAll(u => ids.Contains(u.Id));
                TempData["Message"] = "Selected users deleted.";
                break;
            case "unverified":
                int count = users.RemoveAll(u => !u.IsConfirmed);
                TempData["Message"] = $"Unverified accounts deleted: {count}.";
                break;
            default:
                TempData["Message"] = "Choose an action.";
                return Redirect("/users");
        }

        SaveUsers(users);
        if (current.IsBlocked || !users.Contains(current))
        {
            HttpContext.Session.Remove("userId");
            TempData["Message"] = current.IsBlocked ? "Your account was blocked." : "Your account was deleted.";
            return Redirect("/login");
        }
        return Redirect("/users");
    }

    [HttpPost("/logout")]
    public IActionResult Logout()
    {
        HttpContext.Session.Remove("userId");
        return Redirect("/login");
    }

    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id });
}
