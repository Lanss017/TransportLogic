using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace TransportHub.Models.ViewModels
{
    public class SettingsViewModel
    {
        public IEnumerable<UserRoleViewModel> Users { get; set; }
        public SystemPreferencesViewModel SystemPreferences { get; set; }
    }

    public class UserRoleViewModel
    {
        public string UserId { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public bool IsActive { get; set; }
        public string LastLoginDate { get; set; }
    }

    public class SystemPreferencesViewModel
    {
        public bool EmailNotificationsEnabled { get; set; }
        public bool AutomaticBackupEnabled { get; set; }
        public bool MaintenanceModeEnabled { get; set; }
        public string BackupFrequency { get; set; }
        public string TimeZone { get; set; }
        public string DateFormat { get; set; }
    }
}
