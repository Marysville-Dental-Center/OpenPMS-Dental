// CLAIM-SEEN (docs/specs/claims-move-program.md, "The claim changed meanwhile"): the windows of one row that save it whole through the OpenPMS API (Edit Claim Procedure, Edit Insurance Payment, an insurance
// adjustment, a claim's tracking entry). The version (ETag) of such a save is read just before it, so it says nothing of what the window was opened on: the stored row is compared here, before anything is written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class StoredRowCheck {
		///<summary>With the program's words for them; the others are not named.</summary>
		private static readonly Dictionary<string,string> _dictLabels=new Dictionary<string,string>(StringComparer.Ordinal) { ["InsPayAmt"]="Insurance Paid",["WriteOff"]="Write-off",["DedApplied"]="Deductible",
			["InsPayEst"]="Insurance Estimate",["Status"]="Status",["DateCP"]="Payment Date",["Remarks"]="Remarks",["CheckAmt"]="Amount",["CheckNum"]="Check #",["CheckDate"]="Date",["DateIssued"]="Date Issued",
			["CarrierName"]="Carrier Name",["BankBranch"]="Bank-Branch",["Note"]="Note" };

		///<summary>Throws, so that nothing is written, when the save would write over what somebody else, or the server, changed since the window read the row: a column that is stored with another value than
		///the window read, and than the window saves now. rowStored: the API's row, read with the version that the save goes with. jsonObjectRead, jsonObjectNew: the columns of the save, with the values as they
		///were read and as they are now. dateTimeRead, dateTimeStored: the row's SecDateTEdit; the same one is the same row, whatever the window has worked out since it read it.</summary>
		public static void ThrowIfChanged(string operationId,string what,object rowStored,JsonObject jsonObjectRead,JsonObject jsonObjectNew,DateTime dateTimeRead,DateTimeOffset? dateTimeStored) {
			if(dateTimeStored!=null && dateTimeRead.Year>1880 && PracticeClock.FromApi(dateTimeStored)==dateTimeRead) {
				return;
			}
			JsonObject jsonObjectStored=JsonSerializer.SerializeToNode(rowStored,rowStored.GetType(),ApiJson.Options)!.AsObject();
			List<string> listLines=new List<string>();
			bool isChanged=false;
			foreach(string column in jsonObjectNew.Select(x => x.Key)) {
				PropertyInfo? propertyInfo=rowStored.GetType().GetProperty(column);
				if(propertyInfo==null || !jsonObjectRead.ContainsKey(column) || (dateTimeStored==null && jsonObjectStored[column]==null)) {
					continue;//the API doesn't say it
				}
				string stored=ToText(jsonObjectStored[column]);
				string mine=ToText(jsonObjectNew[column]);
				if(IsSame(stored,ToText(jsonObjectRead[column])) || IsSame(stored,mine)) {
					continue;
				}
				isChanged=true;
				if(_dictLabels.TryGetValue(column,out string? label)) {
					listLines.Add("- "+G(label)+": "+G("now")+" "+ToShown(stored)+", "+G("in this window")+" "+ToShown(mine));
				}
			}
			if(!isChanged) {
				return;
			}
			throw ApiPreconditionFailedException.WithMessage(operationId,"changed_since_read","",string.Format(CultureInfo.InvariantCulture,G("This {0} was changed after this window read it, so nothing was saved."),G(what))
				+(listLines.Count==0 ? "" : "\r\n"+string.Join("\r\n",listLines))+"\r\n\r\n"+G("What you typed is still in the window. Close it and open it again to see what is there now, before you save anything."));
		}

		///<summary>Before a row of a claim is deleted: throws when its payment is not as the window read it, for example since it arrived meanwhile.</summary>
		public static void ThrowIfPaymentChanged(string operationId,Api.ClaimProc claimProcStored,ClaimProc claimProcRead) {
			bool IsMoney(decimal? stored,double read) => stored!=null && Math.Abs(stored.Value-(decimal)read)>=0.005m;
			bool isChanged=(!string.IsNullOrEmpty(claimProcStored.Status) && claimProcStored.Status!=claimProcRead.Status.ToString()) || IsMoney(claimProcStored.InsPayAmt,claimProcRead.InsPayAmt)
				|| IsMoney(claimProcStored.WriteOff,claimProcRead.WriteOff) || (claimProcStored.ClaimPaymentNum!=null && claimProcStored.ClaimPaymentNum!=claimProcRead.ClaimPaymentNum);
			if(!isChanged || (claimProcStored.SecDateTEdit!=null && claimProcRead.SecDateTEdit.Year>1880 && PracticeClock.FromApi(claimProcStored.SecDateTEdit)==claimProcRead.SecDateTEdit)) {
				return;
			}
			throw ApiPreconditionFailedException.WithMessage(operationId,"changed_since_read","",G("This procedure of the claim was changed after this window read it, so nothing was deleted.")+"\r\n- "
				+G("Insurance Paid")+": "+G("now")+" "+(claimProcStored.InsPayAmt??0).ToString("n",CultureInfo.CurrentCulture)+", "+G("in this window")+" "+claimProcRead.InsPayAmt.ToStringNetFx("n",CultureInfo.CurrentCulture)
				+"\r\n\r\n"+G("Close the window and open it again to see what is there now."));
		}

		private static string ToText(JsonNode? jsonNode) {
			if(jsonNode==null) {
				return "";
			}
			if(jsonNode.GetValueKind()==JsonValueKind.Number) {
				return decimal.Parse(jsonNode.ToJsonString(),NumberStyles.Float,CultureInfo.InvariantCulture).ToString("0.######",CultureInfo.InvariantCulture);
			}
			string text=jsonNode.GetValueKind()==JsonValueKind.String ? jsonNode.GetValue<string>() : jsonNode.ToJsonString();
			return text.StartsWith("0001-01-01",StringComparison.Ordinal) ? "" : text.Replace("\r\n","\n").TrimEnd();
		}

		///<summary>An amount or an override that is not set is 0 or -1 for the program, and may be missing in the API's row.</summary>
		private static bool IsSame(string text1,string text2) {
			bool IsNone(string text) => text=="" || text=="0" || text=="-1" || text=="false";
			return text1==text2 || (text1=="" && IsNone(text2)) || (text2=="" && IsNone(text1));
		}

		private static string ToShown(string text) {
			if(text=="") {
				return G("(empty)");
			}
			if(DateOnly.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateOnly dateOnly)) {
				return dateOnly.ToString("d",CultureInfo.CurrentCulture);
			}
			return text.Length>200 ? text.Substring(0,200)+"..." : text;
		}

		private static string G(string text) {
			return Lans.g("StoredRowCheck",text);
		}
	}
}
