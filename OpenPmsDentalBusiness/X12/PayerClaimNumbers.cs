// The payer's claim control number saved on the claim (claim.OrigRefNum) from what the payer sends back: a 277's REF*1K and an ERA claim's CLP07
// once the ERA claim is attached to the claim. It is the number the 837 sends as REF*F8 for a correction, replacement or void, and the one staff
// use to find the claim with the payer (docs/specs/payer-claim-number.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>Which payer claim numbers are saved, and the saving. A number fills an empty claim.OrigRefNum only: one already there (typed by
	///staff or saved before) is never replaced, and a different number is logged by ClaimNum. A rejected 277 claim status saves nothing. A number
	///the program does not take (too long, or a character outside letters, digits, space, '-', '.' and '/') is refused and logged by ClaimNum. Logs
	///carry ClaimNums and reasons only, never the number.</summary>
	public static class PayerClaimNumbers {
		///<summary>REF02 of the 837's REF*F8 carries at most 50 characters.</summary>
		public const int MaxLength=50;
		private const string LogDirectory="Eclaims";

		///<summary>What Edit Claim saves as the claim's OrigRefNum (docs/specs/payer-claim-number.md, section "An Edit Claim already open"): what
		///is typed, except that a number an import filled in while the window was open is kept. textTyped is the box at save, textShown what the
		///window showed (its last fill), origRefNumStored the claim's number in the database now. Only when the window showed none and the box is
		///still empty does the stored number stay; a number the person cleared or typed is saved as it is.</summary>
		public static string GetForEditClaimSave(string textTyped,string textShown,string origRefNumStored) {
			if(textTyped=="" && textShown=="" && !string.IsNullOrEmpty(origRefNumStored)) {
				return origRefNumStored;
			}
			return textTyped;
		}

		///<summary>The number to save: the payer's number trimmed, or "" when nothing is saved. ackCode is a 277 claim status's ack code as the
		///import stores it ("A", "R" or ""; "" also for an ERA); a rejected claim ("R") saves nothing. reasonRefused says why a number given was not
		///taken.</summary>
		public static string GetToSave(string ackCode,string? payerClaimNumber,out string reasonRefused) {
			reasonRefused="";
			if(ackCode=="R") {
				return "";
			}
			string value=(payerClaimNumber??"").Trim();
			if(value=="") {
				return "";
			}
			if(value.Length>MaxLength) {
				reasonRefused="longer than "+MaxLength+" characters";
				return "";
			}
			if(!value.All(IsAllowed)) {
				reasonRefused="a character other than a letter, digit, space, '-', '.' or '/'";
				return "";
			}
			return value;
		}

		private static bool IsAllowed(char c) {
			return (c>='A' && c<='Z') || (c>='a' && c<='z') || (c>='0' && c<='9') || c==' ' || c=='-' || c=='.' || c=='/';
		}

		///<summary>Takes the payer's number for a claim, from source ("277" or "835", for the log): checks it (GetToSave) and fills the claim's empty
		///OrigRefNum with it. ClaimNum 0 (no claim) does nothing.</summary>
		public static void Take(long claimNum,string ackCode,string? payerClaimNumber,string source) {
			if(claimNum==0) {
				return;
			}
			string value=GetToSave(ackCode,payerClaimNumber,out string reasonRefused);
			if(reasonRefused!="") {
				Log("the "+source+"'s payer claim number for claim "+claimNum+" was not saved: "+reasonRefused+".");
			}
			if(value!="") {
				SaveIfEmpty(claimNum,value,source);
			}
		}

		///<summary>Fills claim.OrigRefNum with the number when it is empty; logs the ClaimNum when it already holds a different number. The value goes
		///in as a parameter.</summary>
		public static void SaveIfEmpty(long claimNum,string payerClaimNumber,string source) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),claimNum,payerClaimNumber,source);
				return;
			}
			string command="SELECT OrigRefNum FROM claim WHERE ClaimNum="+POut.Long(claimNum);
			string existing=Db.GetScalar(command)??"";//"" also for a claim deleted meanwhile: the UPDATE below then changes no row.
			if(existing.Trim()==payerClaimNumber) {
				return;
			}
			if(existing.Trim()!="") {
				Log("the "+source+"'s payer claim number for claim "+claimNum+" differs from the one the claim has; the claim's is kept.");
				return;
			}
			command="UPDATE claim SET OrigRefNum="+DbHelper.ParamChar+"paramOrigRefNum WHERE ClaimNum="+POut.Long(claimNum)+" AND OrigRefNum=''";
			Db.NonQ(command,new OdSqlParameter("paramOrigRefNum",OdDbType.Text,payerClaimNumber));
		}

		private static void Log(string line) {
			ODException.SwallowAnyException(() => Logger.WriteLine("Payer claim number: "+line,LogDirectory));
		}
	}
}
