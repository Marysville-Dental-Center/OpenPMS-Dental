// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.8, 3.14 and 4.3): the EOBs of insurance payments and pre-authorizations through the OpenPMS API, which writes and
// deletes the file with its row; and the checks of Database Maintenance over sheets and images.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class EobSaves {
		public const string What="EOB";

		///<summary>Files an EOB of one payment or one pre-authorization; the other number is 0. fileKey: made once for this file.</summary>
		public static EobAttach Attach(byte[] arrayFile,string extension,DateTime dateTCreated,long claimPaymentNum,long claimNumPreAuth,Guid fileKey) {
			JsonObject eob=new JsonObject { ["ClaimPaymentNum"]=SetupListCalls.ToKey(claimPaymentNum),["ClaimNumPreAuth"]=SetupListCalls.ToKey(claimNumPreAuth),
				["DateTCreated"]=Email.ApiEmail.ToDateTimeOffset(dateTCreated)?.ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture),["Extension"]=extension };
			ApiOperation apiOperation=ApiOperations.AttachEob;
			return ImagesCalls.ToRow<EobAttach>(ImagesCalls.SendFile<JsonObject>(apiOperation,"Eob",eob,arrayFile,fileKey).Value,apiOperation,"EobAttach");
		}

		///<summary>Deletes the file, then the row. A file in use is refused, and the EOB stays; one that is gone is no error.</summary>
		public static void Delete(long eobAttachNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetEobAttach,ApiOperations.DeleteEobAttach,"EobAttachNum",eobAttachNum,What);
		}
	}

	public static class ImagesMaintenance {
		private static readonly TimeSpan _timeoutCheck=TimeSpan.FromMinutes(5);

		///<summary>Whether Fix of one of the area's checks goes to the API; Check only reads, as before.</summary>
		public static bool IsCheckRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && ImagesCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words.</summary>
		public static string RunCheck(string checkName,bool verbose) {
			try {
				return ImagesCalls.Save<ImagesMaintenanceCheckResult>(new object(),ApiOperations.RunImagesMaintenanceCheck,ProcedureCalls.ToBody(new RunImagesMaintenanceCheckRequest {
					Check=checkName,Mode=nameof(DbmMode.Fix),Verbose=verbose ? true : (bool?)null }),timeout:_timeoutCheck).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-FORMS: runImagesMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
