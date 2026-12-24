// BUGS-INSURANCE-3 (docs/specs/api-insurance-setup.md, bugs 54 and 55): Trojan's file DELETEDPLANS.TXT, read line by line. It comes from another program, so nothing of a
// line is taken for granted: a line that cannot be used is left out and counted, and the others are read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The plans that Trojan deleted, or is about to. One line each, fields between tabs and in quotes: the Trojan ID, the status (F: finally deleted), one not used,
	///whom to contact (T: Trojan; else the patient), three not used, the reason.</summary>
	public sealed class TrojanDeletedPlans {
		///<summary>A larger file is not Trojan's, and is not read.</summary>
		public const long BytesMax=10L*1024*1024;
		public const int IndexTrojanID=0;
		public const int IndexStatus=1;
		public const int IndexContact=3;
		public const int IndexReason=7;
		private const string STATUS_DELETED="F";
		private const string CONTACT_TROJAN="T";

		///<summary>The lines that can be used, each with at least IndexReason+1 fields. Every one has a Trojan ID.</summary>
		public Collection<string[]> Records { get; }=new Collection<string[]>();
		///<summary>Lines left out because they have no Trojan ID. It would stand for every plan that is not Trojan's.</summary>
		public int CountNoTrojanID { get; private set; }
		///<summary>Lines left out because they end before the field that says whom to contact.</summary>
		public int CountUnreadable { get; private set; }

		public static TrojanDeletedPlans Parse(string text) {
			TrojanDeletedPlans trojanDeletedPlans=new TrojanDeletedPlans();
			foreach(string line in (text??"").Split('\n')) {
				if(string.IsNullOrWhiteSpace(line)) {
					continue;
				}
				List<string> listFields=line.Split('\t').Select(Unquote).ToList();
				if(!IsTrojanID(listFields[IndexTrojanID])) {
					trojanDeletedPlans.CountNoTrojanID++;
					continue;
				}
				if(listFields.Count<=IndexContact) {
					trojanDeletedPlans.CountUnreadable++;
					continue;
				}
				while(listFields.Count<=IndexReason) {
					listFields.Add("");
				}
				trojanDeletedPlans.Records.Add(listFields.ToArray());
			}
			return trojanDeletedPlans;
		}

		///<summary>Whether the text can name a plan at Trojan: it has a letter or a digit. A blank one never does: most plans have none, so it would be the ID of all of them. The
		///database also takes spaces, and in some collations other signs, for nothing.</summary>
		public static bool IsTrojanID(string? trojanID) {
			return trojanID!=null && trojanID.Any(x => (x>='0' && x<='9') || (x>='A' && x<='Z') || (x>='a' && x<='z'));
		}

		///<summary>The lines to report to Trojan, or to the patients.</summary>
		public Collection<string[]> GetToContact(bool isTrojan) {
			return new Collection<string[]>(Records.Where(x => (x[IndexContact].ToUpperInvariant()==CONTACT_TROJAN)==isTrojan).ToList());
		}

		///<summary>The Trojan IDs of the plans that are finally deleted, in the order of the file.</summary>
		public List<string> GetTrojanIDsDeleted() {
			return Records.Where(x => x[IndexStatus]==STATUS_DELETED).Select(x => x[IndexTrojanID]).Distinct(StringComparer.Ordinal).ToList();
		}

		///<summary>What to tell the user about the lines left out, "" when there are none.</summary>
		public string GetSkippedText() {
			if(CountNoTrojanID+CountUnreadable==0) {
				return "";
			}
			string text=Lans.g("Trojan","Lines of Trojan's list of deleted plans that were skipped. No plan was changed for them:");
			if(CountNoTrojanID>0) {
				text+="\r\n"+Lans.g("Trojan","Without a Trojan ID:")+" "+CountNoTrojanID;
			}
			if(CountUnreadable>0) {
				text+="\r\n"+Lans.g("Trojan","Not complete:")+" "+CountUnreadable;
			}
			return text;
		}

		///<summary>A field without the white space around it and without its quotes, if it has any.</summary>
		private static string Unquote(string field) {
			string text=field.Trim();
			if(text.StartsWith("\"",StringComparison.Ordinal)) {
				text=text.Substring(1);
			}
			if(text.EndsWith("\"",StringComparison.Ordinal)) {
				text=text.Substring(0,text.Length-1);
			}
			return text;
		}
	}
}
