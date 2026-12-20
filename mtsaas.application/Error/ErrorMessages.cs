using Core.Constants;

namespace Services.Error
{
    // Every key here has a translation in the front end under COMMON.<KEY>.
    public static class ErrorMessages
    {
        #region Generic Error Keys
        public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
        public const string NotFound = "RESOURCE_NOT_FOUND";
        public const string Conflict = CommonErrorKeys.Conflict;
        public const string RecordModifiedByAnotherUser = CommonErrorKeys.RecordModifiedByAnotherUser;
        public const string InvalidId = "INVALID_ID";
        public const string RequiredVersion = "REQUIRED_VERSION";
        public const string InvalidInput = "INVALID_INPUT";
        public const string InvalidPagingParams = "INVALID_PAGING_PARAMS";
        public const string InvalidPageNumber = "INVALID_PAGE_NUMBER";
        public const string InvalidPageSize = "INVALID_PAGE_SIZE";
        public const string InvalidSortField = "INVALID_SORT_FIELD";
        public const string ValidationFailed = "VALIDATION_FAILED";
        #endregion

        #region Authentication Error Keys
        public const string UserNameOrPasswordInvalid = "AUTH_INVALID_CREDENTIALS";
        public const string UserNotActive = "AUTH_USER_NOT_ACTIVE";
        public const string UserNameAlreadyExists = "AUTH_USER_NAME_EXISTS";
        public const string InvalidUserName = "AUTH_INVALID_USER_NAME";
        public const string WeakPassword = "AUTH_WEAK_PASSWORD";
        public const string NothingToChange = "AUTH_NOTHING_TO_CHANGE";
        public const string UserNotFound = "AUTH_USER_NOT_FOUND";
        public const string NoRefreshTokenFound = "AUTH_NO_REFRESH_TOKEN_FOUND";
        public const string InvalidRefreshToken = "AUTH_INVALID_REFRESH_TOKEN";
        public const string RefreshTokenExpired = "AUTH_REFRESH_TOKEN_EXPIRED";
        public const string ForbiddenAccess = "AUTH_FORBIDDEN_ACCESS";
        public const string Auth_AccessDenied = "AUTH_ACCESS_DENIED";
        public const string Auth_ExternalError = "AUTH_EXTERNAL_ERROR";
        #endregion

        #region Tenant Error Keys
        public const string StoreNotFound = "STORE_NOT_FOUND";
        public const string StoreUnavailable = "STORE_UNAVAILABLE";
        public const string SubscriptionSuspended = "SUBSCRIPTION_SUSPENDED";
        public const string TenantRequired = CommonErrorKeys.TenantRequired;
        public const string TenantMismatch = CommonErrorKeys.TenantMismatch;
        public const string TenantInvalidSubdomain = "TENANT_INVALID_SUBDOMAIN";
        public const string TenantSubdomainReserved = "TENANT_SUBDOMAIN_RESERVED";
        public const string TenantSubdomainExists = "TENANT_SUBDOMAIN_EXISTS";
        public const string TenantMerchantCredentialsRequired = "TENANT_MERCHANT_CREDENTIALS_REQUIRED";
        #endregion

        #region Merchant
        public const string ProductCategoryNotFound = "PRODUCT_CATEGORY_NOT_FOUND";
        public const string ProductCategoryInactive = "PRODUCT_CATEGORY_INACTIVE";
        public const string ProductCategoryHasSubcategories = "PRODUCT_CATEGORY_HAS_SUBCATEGORIES";
        public const string CategoryInvalidParent = "CATEGORY_INVALID_PARENT";
        public const string CategoryParentHasProducts = "CATEGORY_PARENT_HAS_PRODUCTS";
        public const string SubCategoryHasProducts = "SUB_CATEGORY_HAS_PRODUCTS";
        public const string SubCategoryDuplicateName = "SUB_CATEGORY_DUPLICATE_NAME";
        public const string StoreHeroInvalid = "STORE_HERO_INVALID";
        public const string ProductImageNotFound = "PRODUCT_IMAGE_NOT_FOUND";
        public const string FileInvalid = "FILE_INVALID";
        public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
        public const string FileTooLarge = "FILE_TOO_LARGE";
        public const string VideoTooLong = "VIDEO_TOO_LONG";
        public const string OrderInvalidStatus = "ORDER_INVALID_STATUS";
        public const string OrderDeliveredStatusLocked = "ORDER_DELIVERED_STATUS_LOCKED";
        public const string OrderReportInvalidRange = "ORDER_REPORT_INVALID_RANGE";
        public const string StaffInvalidEmail = "STAFF_INVALID_EMAIL";
        public const string StaffEmailExists = "STAFF_EMAIL_EXISTS";
        public const string StaffCannotChangeSelf = "STAFF_CANNOT_CHANGE_SELF";
        public const string StaffLastAdmin = "STAFF_LAST_ADMIN";
        public const string ProductSkuExists = "PRODUCT_SKU_EXISTS";
        #endregion

        #region Storefront
        public const string StoreProductNotAvailable = "STORE_PRODUCT_NOT_AVAILABLE";
        public const string OrderInvalidPhone = "ORDER_INVALID_PHONE";
        public const string OrderInvalidGovernorate = "ORDER_INVALID_GOVERNORATE";
        public const string TooManyRequests = "TOO_MANY_REQUESTS";
        public const string CaptchaFailed = "CAPTCHA_FAILED";
        public const string OrderPhoneLimit = "ORDER_PHONE_LIMIT";
        public const string AccountLocked = "AUTH_ACCOUNT_LOCKED";
        public const string RequestOriginRejected = "REQUEST_ORIGIN_REJECTED";
        public const string RequestTooLarge = "REQUEST_TOO_LARGE";
        #endregion

        #region System Error Keys
        public const string BadRequest_MissingParameter = "BADREQUEST_MISSING_PARAMETER";
        public const string BadRequest_InvalidArgument = "BADREQUEST_INVALID_ARGUMENT";
        public const string Server_NotImplemented = "SERVER_NOT_IMPLEMENTED";
        public const string Server_Timeout = "SERVER_TIMEOUT";
        public const string Server_InvalidOperation = "SERVER_INVALID_OPERATION";
        public const string Server_InternalError = "SERVER_INTERNAL_ERROR";
        #endregion

        #region Default error messages for fallback
        public static readonly Dictionary<string, string> DefaultTexts = new Dictionary<string, string>
        {
            { ServiceUnavailable, "Service is unavailable." },
            { NotFound, "Resource not found." },
            { Conflict, "Resource already exists." },
            { RecordModifiedByAnotherUser, "This record was modified by another user. Please refresh and try again." },
            { InvalidId, "The provided ID is invalid." },
            { RequiredVersion, "Version is required to update the record." },
            { InvalidInput, "The provided input is invalid." },
            { InvalidPagingParams, "Invalid paging parameters provided." },
            { InvalidPageNumber, "Page number must be greater than 0." },
            { InvalidPageSize, "Page size must be between 1 and 1000." },
            { InvalidSortField, "The specified sort field is invalid." },
            { ValidationFailed, "Validation failed." },

            { UserNameOrPasswordInvalid, "Username or password is incorrect." },
            { UserNotActive, "User is not active." },
            { UserNameAlreadyExists, "Username is already registered." },
            { InvalidUserName, "Username is not valid." },
            { WeakPassword, "Password does not meet the password rules." },
            { NothingToChange, "Send a new user name, a new password, or both." },
            { UserNotFound, "User not found." },
            { NoRefreshTokenFound, "No refresh token found." },
            { InvalidRefreshToken, "Invalid refresh token." },
            { RefreshTokenExpired, "Refresh token expired." },
            { ForbiddenAccess, "You are not allowed to access this resource." },
            { Auth_AccessDenied, "Authentication is required to access this resource." },
            { Auth_ExternalError, "Authentication failed due to an internal error." },

            { StoreNotFound, "Store not found." },
            { StoreUnavailable, "This store is currently unavailable." },
            { SubscriptionSuspended, "Subscription suspended. Please contact the service provider." },
            { TenantRequired, "This action is only available inside a store." },
            { TenantMismatch, "This record belongs to another store." },
            { TenantInvalidSubdomain, "The store link may contain lowercase English letters, digits and hyphens only." },
            { TenantSubdomainReserved, "This store link is reserved." },
            { TenantSubdomainExists, "This store link is already used by another store." },
            { TenantMerchantCredentialsRequired, "The merchant user name and password are required." },

            { ProductCategoryNotFound, "The selected category does not exist." },
            { ProductCategoryInactive, "The selected category is not active." },
            { ProductCategoryHasSubcategories, "This category has sub categories: choose one of them." },
            { CategoryInvalidParent, "Categories go up to three levels: main category, sub category, and one level under it." },
            { CategoryParentHasProducts, "This category has products. Move them to another category before adding sub categories to it." },
            { SubCategoryHasProducts, "A sub category that has products cannot be removed. Move its products first." },
            { SubCategoryDuplicateName, "Two sub categories have the same name." },
            { StoreHeroInvalid, "The cover image must be at least 1200 × 450 pixels, wide (about 8:3)." },
            { ProductImageNotFound, "One of the images was not uploaded. Please upload it again." },
            { FileInvalid, "The file is empty or damaged." },
            { FileTypeNotAllowed, "Only JPG, PNG and WEBP images are allowed." },
            { FileTooLarge, "The file is larger than the allowed size." },
            { VideoTooLong, "The video is longer than the allowed length." },
            { OrderInvalidStatus, "The order status is invalid." },
            { OrderDeliveredStatusLocked, "A delivered order can only be changed to returned, refused, or cancelled." },
            { OrderReportInvalidRange, "The start date must not be after the end date." },
            { StaffInvalidEmail, "Enter a valid email address." },
            { StaffEmailExists, "Another account already uses this email." },
            { StaffCannotChangeSelf, "You cannot change the role or status of your own account, or delete it." },
            { StaffLastAdmin, "The store must keep at least one active administrator." },
            { ProductSkuExists, "Another product already uses this SKU." },

            { StoreProductNotAvailable, "This product is no longer available." },
            { OrderInvalidPhone, "Enter a valid Egyptian mobile number (01XXXXXXXXX)." },
            { OrderInvalidGovernorate, "Choose a governorate from the list." },
            { TooManyRequests, "Too many requests. Please try again in a few minutes." },
            { CaptchaFailed, "Please confirm that you are not a robot and try again." },
            { OrderPhoneLimit, "This phone number has placed too many orders today. Please contact the store." },
            { AccountLocked, "Too many wrong passwords. The account is locked for 15 minutes." },
            { RequestOriginRejected, "The request was refused because it did not come from this site." },
            { RequestTooLarge, "The data sent is larger than allowed." },

            { BadRequest_MissingParameter, "A required parameter is missing." },
            { BadRequest_InvalidArgument, "An argument is invalid." },
            { Server_NotImplemented, "Not implemented." },
            { Server_Timeout, "The request timed out." },
            { Server_InvalidOperation, "Invalid operation." },
            { Server_InternalError, "Internal server error." },
        };
        #endregion

        public static string GetDefaultMessage(string messageKey)
        {
            return DefaultTexts.TryGetValue(messageKey, out var text) ? text : messageKey;
        }
    }
}
