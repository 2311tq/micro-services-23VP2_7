using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using Prometheus;
using Service.Models;
using BCrypt.Net;
namespace AuthService.Controllers;
using AuthService.Services;

[ApiController]
[Route("api/auth")]

public class AuthController : ControllerBase
{

 
    private readonly IMongoCollection<User> _userCollection;
    private readonly TokenService _tokenService;

    private static readonly Counter LoginSuccess =
        Metrics.CreateCounter("auth_login_success_total", "");

    private static readonly Counter LoginFailed =
        Metrics.CreateCounter("auth_login_failed_total", "");

    private static readonly Counter RegisterSuccess =
        Metrics.CreateCounter("auth_register_success_total", "");

    public AuthController(TokenService tokenService)
    {
        _tokenService = tokenService;

        var client = new MongoClient("mongodb://mongodb:27017");
        var db = client.GetDatabase("Numismatic_Club");
        _userCollection = db.GetCollection<User>("Users");
    }

   
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) ||
            string.IsNullOrWhiteSpace(req.Password))
        {
            return BadRequest("Неверные данные");
        }

        if (req.Password.Length < 8)
        {
            return BadRequest("Пароль должен состоять минимум из 8 символов");
        }

        var exists = await _userCollection
            .Find(x => x.Username == req.Username)
            .AnyAsync();

        if (exists)
            return BadRequest("Такой пользователь уже существует");

        var email_exists = await _userCollection
           .Find(x => x.EMail == req.EMail)
           .AnyAsync();

        if (email_exists)
            return BadRequest("Пользователь с такой почтой уже зарегистрирован");

        var user = new User
        {
            Username = req.Username,
            Password = BCrypt.Net.BCrypt.HashPassword(req.Password),
            EMail = req.EMail,
            Country = req.Country,
            Name = req.Name,
            OwnerUserName = req.Username,
            Money_Collection = new List<string>(),
        };

        await _userCollection.InsertOneAsync(user);

        RegisterSuccess.Inc();

        return Ok("Пользователь успешно зарегистрирован");
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var user = await _userCollection
            .Find(x => x.Username == req.Username)
            .FirstOrDefaultAsync();

        if (user == null)
        {
            LoginFailed.Inc();
            return BadRequest("Такого пользователя не существует");
        }

        var valid = BCrypt.Net.BCrypt.Verify(req.Password, user.Password);

        if (!valid)
        {
            LoginFailed.Inc();
            return BadRequest("Пароль введён неверно");
        }

        LoginSuccess.Inc();

        var token = _tokenService.GenerateToken(user.Username);

        return Ok(new { access_token = token });
    }
}

public class RegisterRequest
{
    public string Username { get; set; }
    public string Password { get; set; }
    public string Name { get; set; }
    public string EMail { get; set; }
    public string Country { get; set; }
   


}

public class LoginRequest
{
    public string Username { get; set; }
    public string Password { get; set; }
}