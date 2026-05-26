using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using TelegramQuizBot.Config;
using TelegramQuizBot.Data;
using TelegramQuizBot.Services;
using System.Text; // ??????? ??

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

// ??????? ????????????
builder.Services.Configure<BotConfig>(builder.Configuration.GetSection("BotConfig"));
var botConfig = builder.Configuration.GetSection("BotConfig").Get<BotConfig>()
    ?? throw new InvalidOperationException("BotConfig not configured");

builder.Services.AddSingleton(botConfig);
// ?????????? Telegram ??????
builder.Services.AddSingleton<ITelegramBotClient>(sp =>
    new TelegramBotClient(botConfig.BotToken));

// ??????? ???? ???????
builder.Services.AddSingleton<ITestLoader, TestLoader>();

// ??????? DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// ??????? ??????????
builder.Services.AddControllers();

// ??????? OpenAPI
builder.Services.AddOpenApi();

var app = builder.Build();

// ????????? ???? ????? ???? ?? ?????
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.EnsureCreated();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();


//public static void Main(string[] args)
//{
//    var builder = WebApplication.CreateBuilder(args);

//    // Add services to the container.

//    builder.Services.AddControllers();
//    // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
//    builder.Services.AddOpenApi();

//    var app = builder.Build();

//    // Configure the HTTP request pipeline.
//    if (app.Environment.IsDevelopment())
//    {
//        app.MapOpenApi();
//    }

//    app.UseHttpsRedirection();

//    app.UseAuthorization();


//    app.MapControllers();

//    app.Run();
//}
