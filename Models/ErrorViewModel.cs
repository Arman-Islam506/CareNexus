namespace CareNexus.Models
{
    // Data for the error page (Views/Shared/Error.cshtml)
    public class ErrorViewModel
    {
        public string? RequestId { get; set; }

        // only show the code if we have one
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}
