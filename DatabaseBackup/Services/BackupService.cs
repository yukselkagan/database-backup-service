using Microsoft.Data.SqlClient;

namespace DatabaseBackup.Services
{
    public class BackupService
    {
        private readonly IConfiguration configuration;
        private readonly string connectionString;
        public BackupService(IConfiguration configuration)
        {
            this.configuration = configuration;
            connectionString = configuration.GetConnectionString("DefaultConnection")!;
        }

        /// <summary>
        /// Create a backup of the specified database
        /// </summary>
        public async Task<(bool success, string message, string path)> BackupDatabase()
        {
            string? databaseName = configuration.GetSection("DatabaseName").Value;
            string? backupFolder = configuration.GetSection("BackupFolder").Value;
            string path = "";

            if (string.IsNullOrEmpty(databaseName))
                return (false, "Database name is required", path);

            if (string.IsNullOrEmpty(connectionString))
                return (false, "Connection string is not configured", path);


            if (string.IsNullOrEmpty(backupFolder))
                return (false, "Invalid folder path", path);

            string backupPath = Path.Combine(backupFolder, $"{databaseName}_{DateTime.Now:dd.MM.yyyy_HH.mm.ss}.bak");
            path = backupPath;

            string backupQuery = $@"  
               BACKUP DATABASE [{databaseName}]  
               TO DISK = N'{backupPath}'  
               WITH NOFORMAT, NOINIT,  
               NAME = '{databaseName}-Full Database Backup',  
               SKIP, NOREWIND, NOUNLOAD, STATS = 10";

            try
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                await using var command = new SqlCommand(backupQuery, connection);
                command.CommandTimeout = 0;
                await command.ExecuteNonQueryAsync();

                await connection.CloseAsync();

                return (true, "Backup completed successfully", path);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, path);
            }
        }

        /// <summary>
        /// Create a Stage database, enter a tag to differentiate (e.g. UAT, DEV)
        /// </summary>
        /// <param name="tag">Tag for new database</param>
        public async Task<(bool Success, string Message)> CreateStageDatabase(string tag)
        {
            (bool success, string message, string path) = await BackupDatabase();
            if (!success)
            {
                return (false, message);
            }
            (bool successStageDatabase, string messageStageDatabase) = await RestoreStageDatabase(path, tag);
            if (!successStageDatabase)
            {
                return (false, messageStageDatabase);
            }
            return (true, messageStageDatabase);
        }


        /// <summary>
        /// Restore a database from a backup file to create a Stage database
        /// </summary>
        /// <param name="backupFilePath">Path to the backup (.bak) file</param>
        /// <param name="tag">Tag for new database</param>
        private async Task<(bool Success, string Message)> RestoreStageDatabase(string backupFilePath, string tag)
        {
            if (!System.IO.File.Exists(backupFilePath))
                return (false, $"Backup file does not exist: {backupFilePath}");

            string fileName = Path.GetFileName(backupFilePath);
            string stageDatabaseName = fileName.Split('_')[0] + tag;
            var (logicalDataName, logicalLogName) = await GetLogicalFileNamesAsync(backupFilePath);
            var (defaultDataPath, defaultLogPath) = await GetDefaultSqlPathsAsync();
            string mdfPath = Path.Combine(defaultDataPath, $"{stageDatabaseName}.mdf");
            string ldfPath = Path.Combine(defaultLogPath, $"{stageDatabaseName}_log.ldf");

            string restoreQuery = $@"
                IF EXISTS (SELECT name FROM sys.databases WHERE name = N'{stageDatabaseName}')
                BEGIN
                    ALTER DATABASE [{stageDatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{stageDatabaseName}];
                END;

                RESTORE DATABASE [{stageDatabaseName}]
                FROM DISK = N'{backupFilePath}'
                WITH MOVE '{logicalDataName}' TO N'{mdfPath}',
                     MOVE '{logicalLogName}' TO N'{ldfPath}',
                     REPLACE, STATS = 10;";

            try
            {
                string? connectionString = configuration.GetConnectionString("DefaultConnection");
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                await using var command = new SqlCommand(restoreQuery, connection);
                command.CommandTimeout = 0;
                await command.ExecuteNonQueryAsync();

                await connection.CloseAsync();

                return (true, $"Stage database '{stageDatabaseName}' restored successfully.");
            }
            catch (Exception ex)
            {
                return (false, $"Restore failed: {ex.Message}");
            }
        }

        private async Task<(string logicalDataName, string logicalLogName)> GetLogicalFileNamesAsync(string backupFilePath)
        {
            var sql = "RESTORE FILELISTONLY FROM DISK = @backupFile";

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@backupFile", backupFilePath);

            using var reader = await command.ExecuteReaderAsync();
            string? logicalDataName = null;
            string? logicalLogName = null;

            while (await reader.ReadAsync())
            {
                var logicalName = reader["LogicalName"].ToString();
                var type = reader["Type"].ToString(); // D = data, L = log

                if (type == "D") logicalDataName = logicalName;
                else if (type == "L") logicalLogName = logicalName;
            }

            if (logicalDataName == null || logicalLogName == null)
                throw new InvalidOperationException("Could not determine logical file names from backup.");

            return (logicalDataName, logicalLogName);
        }

        private async Task<(string DataPath, string LogPath)> GetDefaultSqlPathsAsync()
        {
            string? connectionString = configuration.GetConnectionString("DefaultConnection");
            const string query = @"
                SELECT 
                CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS NVARCHAR(4000)) AS DataPath,
                CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS NVARCHAR(4000)) AS LogPath";

            await using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(query, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                var dataPath = reader["DataPath"].ToString();
                var logPath = reader["LogPath"].ToString();
                return (dataPath!, logPath!);
            }

            throw new InvalidOperationException("Could not get SQL Server default paths.");
        }



    }
}
