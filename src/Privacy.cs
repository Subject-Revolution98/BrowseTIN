using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BrowseTIN
{
    // Only accept one explicitly configured endpoint; never accept raw browser flags,
    // credentials, PAC URLs, bypass lists or a direct-fallback proxy chain.
    internal static class NetworkPrivacy
    {
        internal static bool TryProxy(string input, out string endpoint)
        {
            endpoint="";
            string value=(input??"").Trim();
            if (value.Length==0) return true;
            if (value.Length>320) return false;
            var m=Regex.Match(value,@"\A(https?|socks5)://(\[[0-9A-Fa-f:.]+\]|[A-Za-z0-9][-A-Za-z0-9.]*):([0-9]{1,5})\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if (!m.Success) return false;
            string host=m.Groups[2].Value;
            UriHostNameType type=Uri.CheckHostName(host);
            if (type!=UriHostNameType.Dns && type!=UriHostNameType.IPv4 && type!=UriHostNameType.IPv6) return false;
            int port;
            if (!Int32.TryParse(m.Groups[3].Value,NumberStyles.None,CultureInfo.InvariantCulture,out port)||port<1||port>65535)
                return false;
            endpoint=m.Groups[1].Value.ToLowerInvariant()+"://"+host.ToLowerInvariant()+":"+port.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        internal static string BrowserArguments(string endpoint)
        {
            string normalized;
            if (!TryProxy(endpoint,out normalized))
                throw new ArgumentException("Invalid custom proxy; clear or correct it in privacy settings.");
            return normalized.Length==0?"":"--proxy-server="+normalized;
        }
    }
}
