using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using RestaurantApplicationAPI.Configuration;
using RestaurantApplicationAPI.DBContext;
using RestaurantApplicationAPI.Messaging.Contracts;
using RestaurantApplicationAPI.Messaging.Inbox;
using RestaurantApplicationAPI.Messaging.Outbox;
using RestaurantApplicationAPI.Messaging.RabbitMQ;
using RestaurantApplicationAPI.Middleware;
using RestaurantApplicationAPI.Models;
using RestaurantApplicationAPI.Repository;
using RestaurantApplicationAPI.RepositoryContracts;
using RestaurantApplicationAPI.ServiceContracts;
using RestaurantApplicationAPI.Services;
using System.Text;

Env.Load();
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Enter your JWT access token."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});

var redisConnection = builder.Configuration["REDIS"];

if (string.IsNullOrWhiteSpace(redisConnection))
    throw new InvalidOperationException("REDIS connection string is missing from environment variables.");

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "RestaurantApplication:";
});

builder.Services.Configure<RabbitMQSettings>(options =>
{
    options.HostName = builder.Configuration["RABBITMQ_HOST"] ?? "localhost";
    options.Port = int.Parse(builder.Configuration["RABBITMQ_PORT"] ?? "5672");
    options.UserName = builder.Configuration["RABBITMQ_USERNAME"]!;
    options.Password = builder.Configuration["RABBITMQ_PASSWORD"]!;
});

builder.Services.AddDbContext<ApplicationDBContext>(options => options.UseSqlServer(builder.Configuration["DB_CONNECTION_STRING"]));

builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>()
    .AddEntityFrameworkStores<ApplicationDBContext>()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IJWTTokenService, JWTTokenService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IPermissionRepository, PermissionRepository>();
builder.Services.AddScoped<IUsersService, UsersService>();
builder.Services.AddScoped<IUserRolesRepository, UserRolesRepository>();
builder.Services.AddScoped<IUserRolesService, UserRolesService>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<ICacheService, CacheService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOutboxRepository, OutboxRepository>();

builder.Services.AddSingleton<RabbitMQConnection>();
builder.Services.AddSingleton<RabbitMQTopology>();
builder.Services.AddSingleton<RabbitMQRetryPublisher>();
builder.Services.AddScoped<RabbitMQPublisher>();
builder.Services.AddScoped<IMessagePublisher>(provider => provider.GetRequiredService<RabbitMQPublisher>());
builder.Services.AddScoped<KitchenOrderProcessor>();
builder.Services.AddHostedService<OutboxBackgroundService>();
builder.Services.AddHostedService<KitchenOrderConsumer>();

builder.Services.Configure<JWTSettings>(builder.Configuration.GetSection("JwtSettings"));

var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JWTSettings>()
    ?? throw new InvalidOperationException("JWTSettings configuration is missing.");

if (string.IsNullOrWhiteSpace(jwtSettings.SecretKey))
    throw new InvalidOperationException("JWT secret key is missing.");

if (Encoding.UTF8.GetByteCount(jwtSettings.SecretKey) < 32)
    throw new InvalidOperationException("JWT secret key must be at least 32 bytes for HS256.");

if (jwtSettings.ExpirationMinutes <= 0)
    throw new InvalidOperationException("JWT expiration must be greater than zero.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        ValidateIssuerSigningKey = true,

        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,

        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSettings.SecretKey))
    };
});

builder.Services.AddAuthorization(options => 
{ options.DefaultPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser().Build(); });

var app = builder.Build();

app.UseMiddleware<GlobalExceptionHandler>();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ApplicationDBContext>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();

    await IdentitySeeder.SeedAsync(context, userManager, roleManager, app.Configuration);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();