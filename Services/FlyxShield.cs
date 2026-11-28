using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace FlyxBrowser.Services;

public class FlyxShield
{
    private static readonly HashSet<string> BlockedDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        // Google Ads & Analytics
        "google-analytics.com",
        "googletagmanager.com",
        "doubleclick.net",
        "googlesyndication.com",
        "googleadservices.com",
        "pagead2.googlesyndication.com",
        "adservice.google.com",
        "partner.googleadservices.com",

        // Common Ad Networks
        "adnxs.com",
        "criteo.com",
        "criteo.net",
        "outbrain.com",
        "taboola.com",
        "rubiconproject.com",
        "pubmatic.com",
        "openx.net",
        "adroll.com",
        "casalemedia.com",
        "bidswitch.net",
        "smartadserver.com",
        "popads.net",
        "propellerads.com",
        "trafficjunky.com",

        // Trackers & Telemetry
        "scorecardresearch.com",
        "quantserve.com",
        "hotjar.com",
        "mouseflow.com",
        "clarity.ms",
        "mixpanel.com",
        "segment.io",
        "segment.com",
        "fullstory.com",
        "heapanalytics.com",
        "mc.yandex.ru",

        // Social Trackers
        "pixel.facebook.com",
        "analytics.twitter.com",
        "ads-twitter.com",
        "ads.linkedin.com",
        "analytics.tiktok.com",

        // Regional (PL / EU) Ads
        "gemius.pl",
        "adocean.pl",
        "wp.pl/adv",

        // Crypto Miners
        "coinhive.com",
        "crypto-loot.com",
        "coin-have.com",
        "minr.pw"
    };

    private static readonly string[] BlockedSubstrings =
    [
        "/ads.js",
        "/adframe.js",
        "/google-analytics.js",
        "/gtag/js",
        "/analytics.js",
        "/track.js",
        "/beacon.js",
        "doubleclick.net/",
        "pagead/js/adsbygoogle.js",
        "clarity.ms/tag/"
    ];

    public bool IsEnabled { get; set; } = true;
    public long BlockedRequestsCount { get; private set; }
    public long EstimatedBytesSaved { get; private set; }

    public event Action<string>? RequestBlocked;

    public bool ShouldBlock(Uri? uri)
    {
        if (!IsEnabled || uri == null) return false;

        string host = uri.Host;
        string fullUrl = uri.AbsoluteUri;

        // Domain check (with subdomains)
        foreach (var blocked in BlockedDomains)
        {
            if (host.Equals(blocked, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + blocked, StringComparison.OrdinalIgnoreCase))
            {
                RecordBlock(fullUrl);
                return true;
            }
        }

        // Substring / Path check
        foreach (var sub in BlockedSubstrings)
        {
            if (fullUrl.Contains(sub, StringComparison.OrdinalIgnoreCase))
            {
                RecordBlock(fullUrl);
                return true;
            }
        }

        return false;
    }

    private void RecordBlock(string url)
    {
        BlockedRequestsCount++;
        // Conservative average ~180KB saved per blocked JS/ad asset
        EstimatedBytesSaved += 180 * 1024;
        RequestBlocked?.Invoke(url);
    }

    public void ResetStats()
    {
        BlockedRequestsCount = 0;
        EstimatedBytesSaved = 0;
    }
}
