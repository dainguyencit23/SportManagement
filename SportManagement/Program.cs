using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SportManagement.Data;
using SportManagement.Hubs;
using SportManagement.Middlewares;
using SportManagement.Models;
using SportManagement.Repositories.Implements;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Implements;
using SportManagement.Services.Interfaces;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var paymentGatewayProvider = builder.Configuration["PaymentGateway:Provider"] ?? "Mock";
var useMockPaymentGateway = builder.Environment.IsDevelopment();
if (useMockPaymentGateway && string.Equals(paymentGatewayProvider, "VnPaySandbox", StringComparison.OrdinalIgnoreCase))
{
    throw new NotSupportedException("PaymentGateway:Provider=VnPaySandbox is not implemented yet.");
}
if (useMockPaymentGateway && !string.Equals(paymentGatewayProvider, "Mock", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException($"Unsupported PaymentGateway:Provider '{paymentGatewayProvider}'.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DBConnection")
    )
);

var firebaseJson = builder.Configuration["Firebase:CredentialJson"];
var firebasePath = builder.Configuration["Firebase:CredentialPath"];

GoogleCredential? firebaseCredential = null;

if (!string.IsNullOrWhiteSpace(firebaseJson))
{
    firebaseCredential = GoogleCredential.FromJson(firebaseJson);
}
else if (!string.IsNullOrWhiteSpace(firebasePath) && File.Exists(firebasePath))
{
    firebaseCredential = GoogleCredential.FromFile(firebasePath);
}

if (firebaseCredential != null && FirebaseApp.DefaultInstance == null)
{
    FirebaseApp.Create(new AppOptions
    {
        Credential = firebaseCredential
    });
}

// Add interface to use (có interface nào thì thêm đó)

//REpositories
builder.Services.AddScoped<IBookingRecoveryRepository, BookingRecoveryRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IBookingServiceRepository, BookingServiceRepository>();
builder.Services.AddScoped<IBookingSlotRepository, BookingSlotRepository>();
builder.Services.AddScoped<IFavoriteRepository, FavoriteRepository>();
builder.Services.AddScoped<IFieldRepository, FieldRepository>();
builder.Services.AddScoped<IHoldSlotRepository, HoldSlotRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IRefundRepository, RefundRepository>();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();
builder.Services.AddScoped<IServiceRepository, ServiceRepository>();
builder.Services.AddScoped<ISportCenterRepository, SportCenterRepository>();
builder.Services.AddScoped<ITimeSlotRepository, TimeSlotRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRoleRepository, RoleRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

//Services
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();
builder.Services.AddScoped<IBookingSlotService, BookingSlotService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IAvailabilityService, AvailabilityService>();
builder.Services.AddScoped<IHoldSlotService, HoldSlotService>();
builder.Services.AddScoped<IPricingService, PricingService>();
builder.Services.AddScoped<IBookingExtraService, BookingExtraService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IGoogleTokenValidator, FirebaseTokenValidator>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IRefundService, RefundService>();
builder.Services.Configure<RefundPolicyOptions>(
    builder.Configuration.GetSection(RefundPolicyOptions.SectionName));
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.Configure<PaymentOptions>(
    builder.Configuration.GetSection(PaymentOptions.SectionName));

builder.Services.AddHttpClient();
builder.Services.AddSingleton<InMemoryGatewayTransactionStore>();
builder.Services.AddSingleton<MockVnPayGateway>();
if (useMockPaymentGateway)
{
    builder.Services.AddSingleton<IPaymentGateway>(services => services.GetRequiredService<MockVnPayGateway>());
}
else
{
    builder.Services.AddSingleton<IPaymentGateway, UnavailablePaymentGateway>();
}

builder.Services.AddScoped<ISportCenterService, SportCenterService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IAdminUnitService, AdminUnitService>();
builder.Services.AddScoped<IFieldService, FieldService>();
builder.Services.AddScoped<IRecoveryOptionService, RecoveryOptionService>();
builder.Services.AddScoped<IBookingRecoveryService, BookingRecoveryService>();
builder.Services.AddScoped<IRecoveryClosureService, RecoveryClosureService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IServiceCatalogService, ServiceCatalogService>();
builder.Services.AddScoped<ITimeSlotService, TimeSlotService>();

// Uploaded images (sport center photos, avatars) are stored on disk under FileStorage:RootPath.
builder.Services.Configure<FileStorageOptions>(
    builder.Configuration.GetSection(FileStorageOptions.SectionName));
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();

// Email configuration
builder.Services.Configure<EmailOptions>(
    builder.Configuration.GetSection("Email"));
// ADDED: Binds the configured slot-hold duration.
builder.Services.Configure<HoldSlotOptions>(
    builder.Configuration.GetSection("HoldSlot"));
builder.Services.Configure<RecoverySettings>(
    builder.Configuration.GetSection(RecoverySettings.SectionName));
// ADDED: Binds the VNPay-shaped mock and future sandbox settings from PaymentGateway.
builder.Services.Configure<VnPayOptions>(
    builder.Configuration.GetSection("PaymentGateway"));
builder.Services.Configure<SportManagement.Services.BackgroundJobs.BackgroundJobsOptions>(
    builder.Configuration.GetSection(SportManagement.Services.BackgroundJobs.BackgroundJobsOptions.SectionName));
builder.Services.AddHostedService<SportManagement.Services.BackgroundJobs.BackgroundJobsService>();

if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:Host"]))
{
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
}
else if (builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<IEmailSender, LogEmailSender>();
}
else
{
    throw new InvalidOperationException("Email:Host must be configured outside Development.");
}

// SignalR
builder.Services.AddSignalR();
// Add services to the container.
builder.Services.AddControllers();
// ADDED: Turns service exceptions into ProblemDetails responses with the right status code (404, 400, 403, 409...).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
//builder.Services.AddSwaggerGen();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Dán accessToken từ /api/auth/login vào đây, KHÔNG gõ chữ \"Bearer\" (Swagger tự thêm).",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference
            {
                Type = ReferenceType.SecurityScheme,
                Id = "Bearer"
            }
        },
        new string[] {}
        }
    });
});
// Thêm Authentication & JWT
var key = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is not configured.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        //Nếu hay bị lỗi 401 thì có thể chuyển ValidateIssuer và ValidateAudience thành false
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;

            if (!string.IsNullOrEmpty(accessToken) &&
                path.StartsWithSegments("/hubs/notifications"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        },

        OnTokenValidated = async context =>
        {
            var sub = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(sub, out var userId))
            {
                context.Fail("Invalid token.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var status = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => (UserStatus?)u.Status)
                .FirstOrDefaultAsync();

            if (status != UserStatus.Active)
                context.Fail("Account is not active.");
        }
    };
});
builder.Services.AddAuthorization();
var app = builder.Build();
if (!useMockPaymentGateway)
    app.Logger.LogWarning("No production payment gateway is configured; payments are unavailable in this environment.");
// Test Connecton
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    bool connected = await db.Database.CanConnectAsync();

    Console.WriteLine(connected
        ? "DATABASE CONNECTED SUCCESSFULLY!"
        : "DATABASE CONNECTION FAILED!");

    // ADDED (C1): Required data (roles, time slots, provinces/wards, admin) and, in Development, sample data.
    if (connected)
    {
        try
        {
            await DbSeeder.SeedAsync(db, app.Configuration, app.Environment, app.Logger);
        }
        catch (Exception exception)
        {
            app.Logger.LogError(exception, "Seeding required data failed; the application keeps running.");
        }
    }
}

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseHttpsRedirection();

// Serves uploaded files at FileStorage:RequestPath (default /uploads).
var fileStorageOptions = app.Configuration.GetSection(FileStorageOptions.SectionName).Get<FileStorageOptions>() ?? new FileStorageOptions();
var uploadsRoot = fileStorageOptions.ResolveRoot(app.Environment.ContentRootPath);
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
    RequestPath = fileStorageOptions.NormalizedRequestPath,
    OnPrepareResponse = ctx => ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");
app.Run();
