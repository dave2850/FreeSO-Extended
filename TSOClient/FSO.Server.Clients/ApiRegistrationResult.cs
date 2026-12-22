namespace FSO.Server.Clients
{
    /// <summary>
    /// Response from userapi/registration. Contains the created user on success, or an error.
    /// If neither is present, the server did not give a valid response.
    /// </summary>
    public class ApiRegistrationResult
    {
        public string username { get; set; }
        public string error { get; set; }
        public string error_description { get; set; }

        public bool Success
        {
            get { return string.IsNullOrEmpty(error) && !string.IsNullOrEmpty(username); }
        }

        /// <summary>
        /// The most specific error code available, or null if the server did not provide one.
        /// </summary>
        public string ErrorCode
        {
            get { return string.IsNullOrEmpty(error_description) ? error : error_description; }
        }
    }
}
