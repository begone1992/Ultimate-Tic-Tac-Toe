using UltimateTicTacToe.Api.Hubs;
using UltimateTicTacToe.Api.Infrastructure;
using UltimateTicTacToe.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// -------------------------------------------------------------------------
// Services
// -------------------------------------------------------------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// SignalR — built into ASP.NET Core 8, no extra package needed
builder.Services.AddSignalR();

// In-memory storage (singleton — shared across all requests and hub connections)
builder.Services.AddSingleton<InMemoryGameStore>();

// Game services
builder.Services.AddSingleton<IGameRoomService, GameRoomService>();
builder.Services.AddSingleton<IGameService, GameService>();

// CORS — allow SignalR clients from any origin in development
builder.Services.AddCors(options =>
{
    options.AddPolicy("SignalRPolicy", policy =>
        policy.AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()
              .SetIsOriginAllowed(_ => true));
});

var app = builder.Build();

// -------------------------------------------------------------------------
// Middleware pipeline
// -------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseCors("SignalRPolicy");
app.UseAuthorization();

app.MapControllers();

// SignalR hub endpoint
app.MapHub<GameHub>("/hubs/game");

app.Run();
