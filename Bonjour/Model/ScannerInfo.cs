namespace Bonjour
{
    public class ScannerInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }

        /// <summary>twain ou wia. wia é o scanner normal do Windows.</summary>
        public string Driver { get; set; }

        public bool HasTwain { get; set; }
        public bool HasWia { get; set; }
        public string TwainName { get; set; }
        public string WiaId { get; set; }
        public bool Feeder { get; set; }
        public bool Flatbed { get; set; }
        public bool Duplex { get; set; }
        public bool CapabilitiesKnown { get; set; }

        public override string ToString()
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                return HasTwain ? "Scanner (TWAIN)" : "Scanner (Windows)";
            }

            return Name + (HasTwain ? " (TWAIN)" : " (Windows)");
        }
    }
}
