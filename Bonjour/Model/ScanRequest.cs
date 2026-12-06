namespace Bonjour
{
    public class ScanRequest
    {
        public string Scanner { get; set; }
        public string ScannerName { get; set; }
        public string Driver { get; set; }
        public string Source { get; set; }
        public int Dpi { get; set; }
        public bool? Color { get; set; }
        public bool? Duplex { get; set; }
        public string Format { get; set; }
    }
}
