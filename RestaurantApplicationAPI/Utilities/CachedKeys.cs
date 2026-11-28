namespace RestaurantApplicationAPI.Utilities
{
    public static class CachedKeys
    {
        public const string AllRoles = "Roles:All";

        public const string AllUsers = "Users:All";

        public const string AllPermissions = "Permissions:All";

        public static string RoleDetails(string roleId)
        {
            return $"Roles:Details:{roleId}";
        }

        public static string UserDetails(string userId)
        {
            return $"Users:Details:{userId}";
        }

        public static string PermissionDetails(string attribute)
        {
            return $"Permissions:Details:{attribute}";
        }
    }
}