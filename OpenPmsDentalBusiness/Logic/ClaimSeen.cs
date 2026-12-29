// CLAIM-SEEN (docs/specs/claims-move-program.md, "The claim changed meanwhile"): what Edit Claim knows of the claim's row, so that its whole-row
// save through the OpenPMS API never undoes what other work (the sending job, an ERA, a report) wrote while the window was open. The edit lock
// keeps other people out of the claim; it does not keep the API's own work out.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness {
	///<summary>The claim as a window shows it, and for each column the values it had in the database that the window has seen or made itself. A column
	///with another value in the database was changed by other work: Merge keeps that value when the window did not change the column, and names the
	///column when both changed it.</summary>
	public class ClaimSeen {
		///<summary>The columns by the name of the row's field, with the words the window shows for those other work changes.</summary>
		private static readonly Dictionary<string,string> _dictLabels=new Dictionary<string,string>(StringComparer.Ordinal) {
			["ClaimStatus"]="Claim Status",["DateSent"]="Date Sent",["DateResent"]="Date Resent",["DateSentOrig"]="Date Orig Sent",["DateReceived"]="Date Received",
			["DateService"]="Date of Service",["ClaimNote"]="Claim Note",["ReasonUnderPaid"]="Reasons underpaid",["OrigRefNum"]="Original Reference Num",
			["ClaimIdentifier"]="Claim Identifier",["CorrectionType"]="Correction Type",["PreAuthString"]="PreAuth Number",["CustomTracking"]="Custom Tracking",
			["AttachedFlags"]="Attachments",["AttachmentID"]="Attachment ID",["Narrative"]="Narrative",
		};
		///<summary>What people write on a claim. No payment and no split of the window changes them, so another value there is always somebody else's, however close to the window's own work it was saved.</summary>
		private static readonly HashSet<string> _hashSetWritten=new HashSet<string>(StringComparer.Ordinal) { nameof(Claim.ClaimNote),nameof(Claim.ReasonUnderPaid),nameof(Claim.Narrative),
			nameof(Claim.OrigRefNum) };
		private readonly Dictionary<string,string> _dictShown;
		private readonly Dictionary<string,HashSet<string>> _dictKnown;
		private Dictionary<string,string>? _dictBeforeOwn;

		///<summary>claimShown: the row as read, which the window is filled from.</summary>
		public ClaimSeen(Claim claimShown) {
			_dictShown=ToColumns(claimShown);
			_dictKnown=_dictShown.ToDictionary(x => x.Key,x => new HashSet<string>(StringComparer.Ordinal) { x.Value },StringComparer.Ordinal);
		}

		///<summary>Every column saveClaimEdit takes, as it is sent (a blank date and an empty text are the same: nothing).</summary>
		private static Dictionary<string,string> ToColumns(Claim claim) {
			Dictionary<string,string> dictColumns=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(KeyValuePair<string,JsonNode?> pair in ClaimsEditRouted.MakeClaimUpdateJson(claim)) {
				string text=pair.Value==null ? "" : pair.Value.ToJsonString();
				dictColumns[pair.Key]=text=="\"\"" ? "" : text;
			}
			dictColumns[nameof(Claim.CorrectionType)]=claim.CorrectionType.ToString();
			dictColumns[nameof(Claim.ClaimIdentifier)]=claim.ClaimIdentifier??"";
			dictColumns[nameof(Claim.OrigRefNum)]=claim.OrigRefNum??"";
			dictColumns[nameof(Claim.AttachedImages)]=JsonSerializer.Serialize(claim.AttachedImages);
			dictColumns[nameof(Claim.AttachedModels)]=JsonSerializer.Serialize(claim.AttachedModels);
			return dictColumns;
		}

		///<summary>Before a call of the window's own that writes the claim (a payment, a send): claimNow is the row as it is; null for a claim that is
		///gone. AfterOwnWrite then takes what the call changed as the window's own.</summary>
		public void BeforeOwnWrite(Claim? claimNow) {
			_dictBeforeOwn=claimNow==null ? null : ToColumns(claimNow);
		}

		///<summary>After that call: only the columns it changed are known now. What other work had changed before it stays unknown. A value the row had earlier is not known any
		///more: when it stands there again, somebody else put it back.</summary>
		public void AfterOwnWrite(Claim? claimNow) {
			if(claimNow!=null && _dictBeforeOwn!=null) {
				foreach(KeyValuePair<string,string> pair in ToColumns(claimNow)) {
					if(_hashSetWritten.Contains(pair.Key)) {
						continue;
					}
					if(pair.Value!=_dictBeforeOwn[pair.Key] || _dictKnown[pair.Key].Contains(pair.Value)) {
						_dictKnown[pair.Key]=new HashSet<string>(StringComparer.Ordinal) { pair.Value };
					}
				}
			}
			_dictBeforeOwn=null;
		}

		///<summary>A call of the window's own that writes the claim: funcRead reads the row before and after it, funcWrite makes it and says whether it was done. After a refusal
		///nothing counts as the window's own: what changed meanwhile is somebody else's, and the save must not write over it.</summary>
		public bool OwnWrite(Func<Claim?> funcRead,Func<bool> funcWrite) {
			BeforeOwnWrite(funcRead());
			bool isWritten=false;
			try {
				isWritten=funcWrite();
			}
			finally {
				if(!isWritten) {
					_dictBeforeOwn=null;
				}
			}
			if(isWritten) {
				AfterOwnWrite(funcRead());
			}
			return isWritten;
		}

		///<summary>Before the save of claim, the row as the window has it now: claimNow is the row in the database. A column other work changed takes the
		///database's value in claim when the window left it as shown. Returns the words of the columns changed in both, for the refusal; then claim is
		///as it was. Empty: the save may go.</summary>
		public List<string> Merge(Claim claim,Claim claimNow) {
			Dictionary<string,string> dictNew=ToColumns(claim);
			Dictionary<string,string> dictNow=ToColumns(claimNow);
			List<string> listKeep=new List<string>();
			List<string> listBoth=new List<string>();
			foreach(KeyValuePair<string,string> pair in dictNow) {
				if(_dictKnown[pair.Key].Contains(pair.Value) || dictNew[pair.Key]==pair.Value) {
					continue;
				}
				(dictNew[pair.Key]==_dictShown[pair.Key] ? listKeep : listBoth).Add(pair.Key);
			}
			if(listBoth.Count>0) {
				return listBoth.Select(x => _dictLabels.TryGetValue(x,out string? label) ? Lans.g("FormClaimEdit",label) : x).ToList();
			}
			foreach(string column in listKeep) {
				FieldInfo fieldInfo=typeof(Claim).GetField(column)!;
				fieldInfo.SetValue(claim,fieldInfo.GetValue(claimNow));
			}
			return listBoth;
		}

		///<summary>After the save of the row the window has now (listed before Merge by GetShown): what the window shows is that, and what it sent is known.</summary>
		public void Saved(Claim claimShown,Claim claimSent) {
			Dictionary<string,string> dictSent=ToColumns(claimSent);
			foreach(KeyValuePair<string,string> pair in ToColumns(claimShown)) {
				if(pair.Value==dictSent[pair.Key]) {
					_dictKnown[pair.Key].Add(pair.Value);
				}
				_dictShown[pair.Key]=pair.Value;
			}
		}
	}
}
