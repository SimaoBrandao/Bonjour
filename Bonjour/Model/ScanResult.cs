using System.Collections.Generic;

namespace Bonjour
{
    public class ScanResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string FileName { get; set; }
        public string MimeType { get; set; }
        public string Format { get; set; }
        public string Driver { get; set; }
        public string Scanner { get; set; }
        public string Source { get; set; }
        public bool CanFallback { get; set; }
        public byte[] Data { get; set; }
        public List<string> QrCodes { get; set; }
    }
}
