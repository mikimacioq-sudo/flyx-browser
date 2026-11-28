namespace FlyxBrowser.Models;

public enum EcoMode
{
    Balanced,   // Auto-hibernate after 2 min, AdBlock on, Low priority for background tabs
    UltraEco,   // Auto-hibernate after 30s, discard WebView completely, aggressive GC
    Performance // Auto-hibernate disabled / 15 min, max responsiveness
}
