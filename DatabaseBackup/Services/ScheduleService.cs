
namespace DatabaseBackup.Services
{
    public class ScheduleService : BackgroundService
    {
        private readonly IConfiguration configuration;
        private readonly ILogger<ScheduleService> logger;
        private readonly IServiceProvider serviceProvider;
        private string selectedBackupTime;
        private bool serviceActive;

        public ScheduleService(IConfiguration configuration, ILogger<ScheduleService> logger, IServiceProvider serviceProvider)
        {
            this.configuration = configuration;
            this.logger = logger;
            this.serviceProvider = serviceProvider;
            selectedBackupTime = configuration.GetSection("ScheduledBackup:Time").Value ?? "02:00";
            serviceActive = configuration.GetSection("ScheduledBackup:Active").Get<bool>();
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            if (!serviceActive)
            {
                logger.LogInformation("Daily database backup is not active");
                return;
            }

            logger.LogInformation("Daily database backup service started");
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var now = DateTime.Now;
                    var backupTime = TimeSpan.Parse(selectedBackupTime);
                    var scheduledTime = DateTime.Today.Add(backupTime);

                    if (now > scheduledTime)
                        scheduledTime = scheduledTime.AddDays(1);

                    var delay = scheduledTime - now;
                    logger.LogInformation($"Next backup scheduled at {scheduledTime} (in {delay}).");

                    if (delay.TotalSeconds > 0)
                    {
                        Console.WriteLine("delay", delay);
                        await Task.Delay(delay, stoppingToken);
                    }

                    using (var scope = serviceProvider.CreateScope())
                    {
                        var backupService = scope.ServiceProvider.GetRequiredService<BackupService>();
                        (bool success, string message, string path) = await backupService.BackupDatabase();

                        if (success)
                        {
                            logger.LogInformation("Backup succeeded, Path: {Path}", path);
                        }
                        else
                        {
                            logger.LogError("Backup failed: {Message}", message);
                        }
                    }

                    await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
                }
                catch (TaskCanceledException)
                {
                    logger.LogError("Stopped");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error occurred during scheduled backup");
                }
            }
        }

    }
}
