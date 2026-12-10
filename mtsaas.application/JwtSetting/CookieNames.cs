namespace Services.JwtSetting
{
    public static class CookieNames
    {
        public const string AccessToken = "mtsaas_access_token";
        public const string RefreshToken = "mtsaas_refresh_token";
        public const string RefreshJti = "mtsaas_refresh_jti";

        // Readable by the front end (not HttpOnly): the data of the logged-in user.
        public const string UserData = "mtsaas_user_data";
    }
}
