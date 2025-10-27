using DatabaseBackup.Services;
using Microsoft.AspNetCore.Mvc;

namespace DatabaseBackup.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AdminController : ControllerBase
    {
        private readonly BackupService backupService;
        public AdminController(BackupService backupService)
        {
            this.backupService = backupService;
        }

        [HttpPost("create-uat-db")]
        public async Task<IActionResult> CreateUatDatabase()
        {
            (bool success, string message) = await backupService.CreateStageDatabase("UAT");
            if (!success)
            {
                return StatusCode(500, new { error = message });
            }
            return Ok(new { message, date = DateTime.Now });
        }

        [HttpPost("create-dev-db")]
        public async Task<IActionResult> CreateDevDatabase()
        {
            (bool success, string message) = await backupService.CreateStageDatabase("DEV");
            if (!success)
            {
                return StatusCode(500, new { error = message });
            }
            return Ok(new { message, date = DateTime.Now });
        }

        [HttpPost("create-stage-db/{tag}")]
        public async Task<IActionResult> CreateUatDatabase(string tag)
        {
            (bool success, string message) = await backupService.CreateStageDatabase(tag);
            if (!success)
            {
                return StatusCode(500, new { error = message });
            }
            return Ok(new { message, date = DateTime.Now });
        }



        [HttpPost("manual-backup")]
        public async Task<IActionResult> ManualBackup()
        {
            (bool success, string message, string path) = await backupService.BackupDatabase();
            if (!success)
            {
                return StatusCode(500, new { error = message });
            }
            return Ok(new { message, path, date = DateTime.Now });
        }

    }
}
