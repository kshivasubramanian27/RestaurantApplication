using RestaurantApplicationAPI.DTO.Users;
using RestaurantApplicationAPI.Models;
using RestaurantApplicationAPI.RepositoryContracts;
using RestaurantApplicationAPI.ServiceContracts;
using RestaurantApplicationAPI.Utilities;

namespace RestaurantApplicationAPI.Services
{
    public class UsersService : IUsersService
    {
        private readonly IUserRepository _userRepository;

        private readonly ICacheService _cacheService;

        public UsersService(IUserRepository userRepository, ICacheService cacheService)
        {
            _userRepository = userRepository;
            _cacheService = cacheService;
        }

        public async Task<IList<UsersDTO>> GetAllUsers()
        {
            var cachedKey = CachedKeys.AllUsers;

            var cachedData = await _cacheService.GetAsync<IList<UsersDTO>>(cachedKey);

            if (cachedData is not null)
                return cachedData;

            var allUsers = await _userRepository.GetAllUsersAsync();

            var usersDTO = new List<UsersDTO>();

            foreach (var user in allUsers)
            {
                var roles = await _userRepository.GetRoleByUsernameAsync(user);

                usersDTO.Add(new UsersDTO
                {
                    Id = user.Id ?? string.Empty,
                    Username = user.UserName ?? string.Empty,
                    FirstName = user.FirstName ?? string.Empty,
                    LastName = user.LastName ?? string.Empty,
                    Email = user.Email ?? string.Empty,
                    PhoneNumber = user.PhoneNumber ?? string.Empty,
                    Address = user.Address ?? string.Empty,
                    IsActive = user.IsActive,
                    Roles = roles
                });
            }

            await _cacheService.SetAsync(cachedKey, usersDTO);

            return usersDTO;
        }

        public async Task<(bool Success, string Error)> CreateUserAsync(CreateUserRequestDTO request, string creatorUsername)
        {
            var creatingUser = await _userRepository.GetUserByUsernameAsync(creatorUsername);

            if (creatingUser == null)
                return (false, "Creating User account was not found.");

            var creatingUserRole = await _userRepository.GetRoleByUsernameAsync(creatingUser);

            var creatorLevel = creatingUserRole
                .Where(role => RoleHierarchy.RoleHierarchyDict.ContainsKey(role))
                .Select(role => RoleHierarchy.RoleHierarchyDict[role])
                .DefaultIfEmpty(0).Max();

            if (creatorLevel == 0)
                return (false, "You are not authorized to create users.");

            if (!RoleHierarchy.RoleHierarchyDict.TryGetValue(request.RoleName, out var requestedLevel))
                return (false, "The selected role is invalid.");

            if (requestedLevel > creatorLevel)
                return (false, "You cannot create a user with a higher-level role.");

            var newUser = new ApplicationUser
            {
                UserName = request.Username,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                PhoneNumber = request.PhoneNumber,
                Address = request.Address,
                IsActive = request.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            var result = await _userRepository.CreateUserAsync(newUser, request.Password, request.RoleName);

            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(error => error.Description));

                return (false, errors);
            }

            await _cacheService.RemoveAsync(CachedKeys.AllUsers);

            return (true, string.Empty);
        }

        public async Task<UsersDTO> GetUserByIdAsync(string userId)
        {
            var cachedKey = CachedKeys.UserDetails(userId);

            var cachedData = await _cacheService.GetAsync<UsersDTO>(cachedKey);

            if (cachedData is not null)
                return cachedData;

            var user = await _userRepository.GetUserByIdAsync(userId);

            var userRole = await _userRepository.GetRoleByUsernameAsync(user);

            var usersDTO =  new UsersDTO
            {
                Id = user.Id ?? string.Empty,
                Username = user.UserName ?? string.Empty,
                FirstName = user.FirstName ?? string.Empty,
                LastName = user.LastName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Address = user.Address ?? string.Empty,
                IsActive = user.IsActive,
                Roles = userRole
            };

            await _cacheService.SetAsync(cachedKey, usersDTO);

            return usersDTO;
        }

        public async Task<(bool Success, string Error)> UpdateUserAsync(UpdateUserDTO request, string currentUserId)
        {
            var currentUser = await _userRepository.GetUserByIdAsync(currentUserId);

            if (currentUser == null)
                return (false, "The current user account was not found.");

            var targetUser = await _userRepository.GetUserByIdAsync(request.Id);

            if (targetUser == null)
                return (false, "The user you are trying to update was not found.");

            var currentUserRoles = await _userRepository.GetRoleByUsernameAsync(currentUser);

            var currentUserLevel = currentUserRoles.Where(role => RoleHierarchy.RoleHierarchyDict.ContainsKey(role))
                                                    .Select(role => RoleHierarchy.RoleHierarchyDict[role])
                                                    .DefaultIfEmpty(0).FirstOrDefault();

            if (currentUserLevel == 0)
                return (false, "You are not authorized to update users.");

            var targetUserRoles = await _userRepository.GetRoleByUsernameAsync(targetUser);

            var targetUserLevel = targetUserRoles.Where(role => RoleHierarchy.RoleHierarchyDict.ContainsKey(role))
                                                    .Select(role => RoleHierarchy.RoleHierarchyDict[role])
                                                    .DefaultIfEmpty(0).FirstOrDefault();

            if (targetUserLevel > currentUserLevel)
                return (false, "You cannot edit a user with a higher-level role than your own.");

            var isEditingOwnAccount = string.Equals(currentUser.Id, targetUser.Id, StringComparison.OrdinalIgnoreCase);

            if (!RoleHierarchy.RoleHierarchyDict.TryGetValue(request.RoleName, out var requestedRoleLevel))
                return (false, "The selected role is invalid.");

            if (requestedRoleLevel > currentUserLevel)
                return (false, "You cannot assign a role higher than your own.");

            var currentRole = targetUserRoles.FirstOrDefault();

            if (isEditingOwnAccount && !string.Equals(currentRole, request.RoleName, StringComparison.OrdinalIgnoreCase))
                return (false, "You cannot change your own role.");

            targetUser.FirstName = request.FirstName;
            targetUser.LastName = request.LastName;
            targetUser.Email = request.Email;
            targetUser.PhoneNumber = request.PhoneNumber;
            targetUser.Address = request.Address;
            targetUser.IsActive = request.IsActive;

            var updateResult = await _userRepository.UpdateUserAsync(targetUser);

            if (!updateResult.Succeeded)
            {
                var errors = string.Join("; ", updateResult.Errors.Select(error => error.Description));

                return (false, errors);
            }

            if (!string.Equals(currentRole, request.RoleName, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(currentRole))
                {
                    var removeResult = await _userRepository.RemoveUserFromRoleAsync(targetUser, currentRole);

                    if (!removeResult.Succeeded)
                    {
                        var errors = string.Join("; ", removeResult.Errors.Select(error => error.Description));

                        return (false, errors);
                    }
                }

                var addResult = await _userRepository.AddUserToRoleAsync(targetUser, request.RoleName);

                if (!addResult.Succeeded)
                {
                    var errors = string.Join("; ", addResult.Errors.Select(error => error.Description));

                    return (false, errors);
                }
            }

            await _cacheService.RemoveAsync(CachedKeys.AllUsers);
            await _cacheService.RemoveAsync(CachedKeys.UserDetails(request.Id));

            return (true, string.Empty);
        }

        public async Task<(bool Success, string? Error)> DeleteUserAsync(string userId, string currentUserId)
        {
            var user = await _userRepository.GetUserByIdAsync(userId);

            if (user == null)
                return (false, "User not found.");

            if (user.Id == currentUserId)
                return (false, "You cannot delete your own account.");

            var targetUserRoles = await _userRepository.GetRoleByUsernameAsync(user);

            if (targetUserRoles == null || targetUserRoles.Count == 0)
                return (false, "The user does not have a valid role.");

            var currentUser = await _userRepository.GetUserByIdAsync(currentUserId);

            if (currentUser == null)
                return (false, "Current user not found.");

            var currentUserRoles = await _userRepository.GetRoleByUsernameAsync(currentUser);

            if (currentUserRoles == null || currentUserRoles.Count == 0)
                return (false, "Current user does not have a valid role.");

            var targetRole = targetUserRoles.First();
            var currentRole = currentUserRoles.First();

            var hierarchy = RoleHierarchy.RoleHierarchyDict;

            if (!hierarchy.TryGetValue(targetRole, out var targetRoleLevel))
                return (false, "Target user's role is invalid.");

            if (!hierarchy.TryGetValue(currentRole, out var currentRoleLevel))
                return (false, "Current user's role is invalid.");

            if (targetRoleLevel > currentRoleLevel)
                return (false, "You cannot delete a user with a higher role.");

            var result = await _userRepository.DeleteUserAsync(user);

            if (!result.Succeeded)
            {
                var error = string.Join(", ", result.Errors.Select(e => e.Description));

                return (false, error);
            }

            await _cacheService.RemoveAsync(CachedKeys.AllUsers);
            await _cacheService.RemoveAsync(CachedKeys.UserDetails(userId));

            return (true, null);
        }
    }
}