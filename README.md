# Database Backup Service

This application automatically backs up databases at a scheduled time and creates copy databases for different stages, such as UAT and DEV. Enter backup folder and target database information in the appsettings.json file.

```
"BackupFolder": "C:\\WebRepo\\General\\databasebackup",
"DatabaseName": "WorkshopDb",
"ConnectionStrings": {
  "DefaultConnection": "Server=KHAN;Database=master;Trusted_Connection=True;TrustServerCertificate=True;"
},
```

Select the scheduled time

```
"ScheduledBackup": {
  "Active": true,
  "Time": "02:00"
}
```

Run the application. It will automatically create database backup at scheduled time as .bak file in the selected folder.
This application also provides API endpoint for manual interactions. You can create database backup manually through the API endpoint. Additionally, there are three endpoints for creating UAT, DEV, and custom stage databases.





