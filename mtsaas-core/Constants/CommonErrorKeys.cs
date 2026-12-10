namespace Core.Constants
{
    // Error keys raised from the infrastructure layer.
    // Services.Error.ErrorMessages re-exposes them next to the rest of the keys.
    public static class CommonErrorKeys
    {
        public const string Conflict = "RESOURCE_CONFLICT";
        public const string RecordModifiedByAnotherUser = "RECORD_MODIFIED_BY_ANOTHER_USER";
        public const string TenantRequired = "TENANT_REQUIRED";
        public const string TenantMismatch = "TENANT_MISMATCH";
    }
}
