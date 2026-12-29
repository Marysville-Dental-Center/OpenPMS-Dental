// READS-SETUP (docs/port-notes/READS-SETUP.md, section 9): the facts about the database server that About, Computers and Database Maintenance show, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ServerInfo {
		public static GetServerInfoResponse Get() {
			return SetupListCalls.Send<GetServerInfoResponse>(new ApiCall(ApiOperations.GetServerInfo)).Value!;
		}

		///<summary>As Computers.GetServiceInfo gives them: service name, service comment, server name, version, database name. The name of the service is not told: nobody can act on it from here.</summary>
		public static List<string> ToServiceInfo(GetServerInfoResponse getServerInfoResponse) {
			return new List<string> { "",getServerInfoResponse.VersionComment,getServerInfoResponse.HostName,getServerInfoResponse.Version,getServerInfoResponse.DatabaseName };
		}
	}
}
