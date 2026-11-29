// The address of the practice's OpenPMS API server. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.4 and 3.11).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A checked "host[:port]" (ApiConnectionConfig.GetAddressProblem): the host in lower case, the port (443 when none was given), and the base
	///URI https://host:port/api/v1/ every request is relative to. Immutable.</summary>
	public sealed class ApiAddress {
		public string Host { get; }
		public int Port { get; }
		///<summary>https://host:port/api/v1/</summary>
		public Uri BaseUri { get; }

		private ApiAddress(string host,int port) {
			Host=host;
			Port=port;
			BaseUri=new Uri("https://"+host+":"+port.ToString(CultureInfo.InvariantCulture)+"/api/v1/",UriKind.Absolute);
		}

		///<summary>The address, or null with the reason in problem.</summary>
		public static ApiAddress? TryParse(string? text,out string problem) {
			problem=ApiConnectionConfig.GetAddressProblem(text??"",out string host,out int port);
			if(problem!="") {
				return null;
			}
			return new ApiAddress(host,port);
		}

		///<summary>The address; throws ArgumentException with the reason when text is not one.</summary>
		public static ApiAddress Parse(string? text) {
			ApiAddress? apiAddress=TryParse(text,out string problem);
			if(apiAddress==null) {
				throw new ArgumentException(problem,nameof(text));
			}
			return apiAddress;
		}

		///<summary>Whether uri goes to this server: https, this host and this port, under the base path.</summary>
		public bool IsOwnUri(Uri uri) {
			return uri.IsAbsoluteUri
				&& uri.Scheme==Uri.UriSchemeHttps
				&& string.Equals(uri.Host,Host,StringComparison.OrdinalIgnoreCase)
				&& uri.Port==Port
				&& uri.AbsolutePath.StartsWith(BaseUri.AbsolutePath,StringComparison.Ordinal);
		}

		///<summary>"host", or "host:port" when the port is not 443: as it is stored and shown.</summary>
		public override string ToString() {
			if(Port==ApiConnectionConfig.DefaultPort) {
				return Host;
			}
			return Host+":"+Port.ToString(CultureInfo.InvariantCulture);
		}
	}
}
