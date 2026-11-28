using RestaurantApplicationAPI.DTO.Roles;
using RestaurantApplicationAPI.Models;
using RestaurantApplicationAPI.RepositoryContracts;
using RestaurantApplicationAPI.ServiceContracts;
using RestaurantApplicationAPI.Utilities;

namespace RestaurantApplicationAPI.Services
{
    public class PermissionService : IPermissionService
    {
        private readonly IPermissionRepository _permissionRepository;

        private readonly ICacheService _cacheService;

        public PermissionService(IPermissionRepository permissionRepository, ICacheService cachedService)
        {
            _permissionRepository = permissionRepository;
            _cacheService = cachedService;
        }

        public async Task<ServiceResult<IList<UserPermissionsDTO>>> GetAllPermissionsAsync()
        {
            var cachedKey = CachedKeys.AllPermissions;

            var cachedData = await _cacheService.GetAsync<IList<UserPermissionsDTO>>(cachedKey);

            if (cachedData is not null)
                return ServiceResult<IList<UserPermissionsDTO>>.SuccessResult(cachedData);

            var allPermissions = await _permissionRepository.GetAllPermissionsAsync();

            if (!allPermissions.Success)
                return ServiceResult<IList<UserPermissionsDTO>>.FailureResult(allPermissions.Error, allPermissions.StatusCode);

            List <UserPermissionsDTO> permissions = new();

            foreach (Permission permission in allPermissions.Data)
            {
                permissions.Add(new UserPermissionsDTO
                {
                    Id = permission.Id,
                    Name = permission.Name,
                    Description = permission.Description
                });
            }

            await _cacheService.SetAsync(cachedKey, permissions);

            return ServiceResult<IList<UserPermissionsDTO>>.SuccessResult(permissions);
        }

        public async Task<ServiceResult<Permission>> CreatePermissionAsync(CreateUserPermissionDTO userPermission)
        {
            var permissionExists = await _permissionRepository.GetPermissionDetailsAsync(userPermission.Name);

            if (permissionExists.Success && permissionExists.Data != null)
                return ServiceResult<Permission>.FailureResult("Permission Already Exists", ServiceResultStatus.Conflict);

            if (permissionExists.StatusCode == ServiceResultStatus.Error)
                return ServiceResult<Permission>.FailureResult("Failed to check whether the permission exists.", ServiceResultStatus.Error);

            Permission newPermission = new()
            {
                Id = Guid.NewGuid(),
                Name = userPermission.Name,
                Description = userPermission.Description,
            };

            var result = await _permissionRepository.CreatePermissionAsync(newPermission);

            if (result.Success)
                await _cacheService.RemoveAsync(CachedKeys.AllPermissions);

            return result;
        }

        public async Task<ServiceResult<EditUserPermissionDTO>> GetPermissionByIdAsync(string Id)
        {
            if (!Guid.TryParse(Id, out Guid permissionId))
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Invalid permission ID", ServiceResultStatus.Error);

            var cachedKey = CachedKeys.PermissionDetails(Id);

            var cachedData = await _cacheService.GetAsync<EditUserPermissionDTO>(cachedKey);

            if (cachedData is not null)
                return ServiceResult<EditUserPermissionDTO>.SuccessResult(cachedData);

            var permission = await _permissionRepository.GetPermissionDetailsAsync(Guid.Parse(Id));

            if (permission.StatusCode == ServiceResultStatus.NotFound)
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Permission doesn't exist with this ID", ServiceResultStatus.NotFound);

            if (permission.StatusCode == ServiceResultStatus.Error)
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Failed to get the permission data", ServiceResultStatus.Error);

            if (!permission.Success || permission.Data == null)
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Permission doesn't exist with this ID", ServiceResultStatus.Conflict);

            EditUserPermissionDTO permissionDTO = new()
            {
                Id = permission.Data.Id,
                Name = permission.Data.Name,
                Description = permission.Data.Description
            };

            await _cacheService.SetAsync(cachedKey, permissionDTO);

            return ServiceResult<EditUserPermissionDTO>.SuccessResult(permissionDTO);
        }

        public async Task<ServiceResult<EditUserPermissionDTO>> GetPermissionByNameAsync(string permissionName)
        {
            var permission = await _permissionRepository.GetPermissionDetailsAsync(permissionName);

            if (permission.StatusCode == ServiceResultStatus.NotFound)
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Permission doesn't exist", ServiceResultStatus.NotFound);

            if (permission.StatusCode == ServiceResultStatus.Error)
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Failed to get the permission data", ServiceResultStatus.Error);

            if (!permission.Success || permission.Data == null)
                return ServiceResult<EditUserPermissionDTO>.FailureResult("Permission doesn't exist", ServiceResultStatus.Conflict);

            EditUserPermissionDTO permissionDTO = new()
            {
                Id = permission.Data.Id,
                Name = permission.Data.Name,
                Description = permission.Data.Description
            };

            return ServiceResult<EditUserPermissionDTO>.SuccessResult(permissionDTO);
        }

        public async Task<ServiceResult<EditUserPermissionDTO>> UpdatePermissionAsync(Guid id, EditUserPermissionDTO updatedPermissionDetails)
        {
            var permission = new Permission
            {
                Id = id,
                Name = updatedPermissionDetails.Name,
                Description = updatedPermissionDetails.Description
            };

            var result = await _permissionRepository.UpdatePermissionAsync(permission);

            if (!result.Success || result.Data == null)
                return ServiceResult<EditUserPermissionDTO>.FailureResult(result.Error!, result.StatusCode);

            var updatedDto = new EditUserPermissionDTO
            {
                Id = result.Data.Id,
                Name = result.Data.Name,
                Description = result.Data.Description
            };

            var roleIds = await _permissionRepository.GetRoleIdsByPermissionIdAsync(id);

            await _cacheService.RemoveAsync(CachedKeys.AllPermissions);
            await _cacheService.RemoveAsync(CachedKeys.PermissionDetails(id.ToString()));
            await _cacheService.RemoveAsync(CachedKeys.AllRoles);

            foreach (var roleId in roleIds)
                await _cacheService.RemoveAsync(CachedKeys.RoleDetails(roleId));

            return ServiceResult<EditUserPermissionDTO>.SuccessResult(updatedDto);
        }

        public async Task<ServiceResult<bool>> DeletePermissionAsync(Guid id)
        {
            var roleIds = await _permissionRepository.GetRoleIdsByPermissionIdAsync(id);

            var result = await _permissionRepository.DeletePermissionAsync(id);

            if (!result.Success)
                return ServiceResult<bool>.FailureResult("Failed to delete permission", result.StatusCode);

            await _cacheService.RemoveAsync(CachedKeys.AllPermissions);
            await _cacheService.RemoveAsync(CachedKeys.PermissionDetails(id.ToString()));
            await _cacheService.RemoveAsync(CachedKeys.AllRoles);

            foreach (var roleId in roleIds)
                await _cacheService.RemoveAsync(CachedKeys.RoleDetails(roleId));

            return ServiceResult<bool>.SuccessResult(true);
        }
    }
}