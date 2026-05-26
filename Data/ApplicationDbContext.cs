using Microsoft.EntityFrameworkCore;
using BotUser = Telegram.Bot.Types.User;  // Псевдонім для користувача з Telegram.Bot
using TelegramQuizBot.Models.Entities;

namespace TelegramQuizBot.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<TestResult> TestResults { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.TelegramId).IsUnique();
        });

        modelBuilder.Entity<TestResult>(entity =>
        {
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(e => e.UserId);
        });
    }
}