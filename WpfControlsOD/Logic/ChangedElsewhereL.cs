// A window's save when somebody else changed the same since the window read it: the user sees what is stored now, and decides (docs/port-notes/LOST-CHANGES.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class ChangedElsewhereL {
		private const string LAN="ChangedElsewhere";
		private const int LENGTH_VALUE_MAX=1000;
		///<summary>What was chosen in a module was deleted since it was drawn. The module is read again afterwards.</summary>
		public static void ShowChosenGone(IWin32Window? owner) {
			MessageBox.Show(owner,B.Lans.g(LAN,"What you chose was deleted meanwhile, and nothing was done. The list is read again: please look at it once more."));
		}

		///<summary>Tests only: answers the question instead of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }
		///<summary>What the window calls a field that is not its name in small letters.</summary>
		private static readonly Dictionary<string,string> _dictWords=new Dictionary<string,string>(StringComparer.Ordinal) {
			["AllowedFeeSchedsAutomate"]="Blue Book Feature",["ClassRefs"]="Class List",["ClinicNums"]="Clinics",["DateAdded"]="Date added",["DateDue"]="Due date",["DaysInAdvance"]="Days in advance",["DefaultInterval"]="Default interval",["DunMessage"]="Message",["DateSent"]="Date",["EmailBody"]="E-mail body",["EmailSubject"]="E-mail subject",["EmailType"]="E-mail type",["FeeSchedNum"]="Fee schedule",["FromCode"]="From code",["InsBlueBookAllowedFeeMethod"]="Allowed Fee Method",["InsBlueBookAnonShareEnable"]="Allow anonymous fee sharing",["InsBlueBookUcrFeePercent"]="Standard Provider Fee Percent",
			["InsBlueBookUsePlanNumOverride"]="Use Insurance Plan in hierarchy",["InsIsPending"]="Insurance payment pending",["IsDisabled"]="Disabled",["IsSent"]="Sent",["IsSuperFamily"]="Super family",["MessageBold"]="Bold message",["NoteBold"]="Bold note",
			["OrthoAutoFeeBilledOverride"]="Fee",["OrthoAutoNextClaimDate"]="Next claim date",["ReactivationNote"]="Note",["ReactivationStatus"]="Status",["RecallInterval"]="Interval",
			["RecallStatus"]="Status",["RecallTypeNum"]="Type",["DateRangeFrom"]="Start date",["DateRangeTo"]="End date",["DisableUntilBalance"]="Disable until balance",
			["DisableUntilDate"]="Disable until date",["MedUrgNote"]="Med Urgent",["Medical"]="Medical Summary",["MedicalComp"]="Medical History",["Service"]="Service Notes",["SmokingSnoMed"]="Smoking status",["TimePatternOverride"]="Time pattern",
			["AuthenticationType"]="Email authentication",["AgeAccount"]="Age of account",["AppendToSpecial"]="Append to special recall types",["ClientAcctNumber"]="Account number",["ClinicNum"]="Clinic",["DownloadInbox"]="Download incoming emails",["EmailUsername"]="Username or email address",
			["Pop3ServerIncoming"]="Incoming POP3 server",["PayAmt"]="Payment amount",["PayPlanTemplateName"]="Name",["QueryString"]="Inbox search operators",["SopCode"]="SOP code",["TerminalID"]="Terminal ID",["ToCode"]="To code",["SMTPserver"]="Outgoing SMTP server",["SenderAddress"]="E-mail address of sender",["ServerPort"]="Outgoing port",
			["ServerPortIncoming"]="Incoming port",["UseSSL"]="Use SSL",["UserNum"]="User",
		};
		///<summary>The columns that are amounts of money: shown as such. Any other number says nothing without its name.</summary>
		private static readonly string[] _arrayAmounts={ nameof(B.Statement.BalTotal),nameof(B.Recall.DisableUntilBalance),nameof(B.Statement.InsEst),nameof(B.PatPlan.OrthoAutoFeeBilledOverride),nameof(B.PayPlanTemplate.PayAmt),
			nameof(B.PayPlanTemplate.DownPayment) };

		///<summary>Runs a save. When somebody else changed the same (ApiFieldsChangedException), the user is told what is stored now. Yes: saved over it. No: ApiConfirmDeclinedException, nothing is saved, and
		///what was typed stays in the window. Any other exception is the caller's. funcGetText: a value in words, null for as it is; for a number that is no amount of money: without words only its name is shown.
		///entered: what the user typed, for a box that can lose it.</summary>
		public static void Save(IWin32Window? owner,Action actionSave,Func<string,JsonNode?,string?>? funcGetText=null,string? entered=null) {
			while(true) {
				try {
					actionSave();
					return;
				}
				catch(ApiFieldsChangedException ex) {
					if(!Ask(owner,GetText(ex,funcGetText,entered))) {
						throw new ApiConfirmDeclinedException(ex);
					}
					ex.Accept();
				}
			}
		}

		///<summary>The same. False when the user said No.</summary>
		public static bool TrySave(IWin32Window? owner,Action actionSave,Func<string,JsonNode?,string?>? funcGetText=null,string? entered=null) {
			try {
				Save(owner,actionSave,funcGetText,entered);
				return true;
			}
			catch(ApiConfirmDeclinedException) {
				return false;
			}
		}

		private static bool Ask(IWin32Window? owner,string text) {
			if(FuncAskOverride!=null) {
				return FuncAskOverride(text);
			}
			Cursor.Current=Cursors.Default;
			return MessageBox.Show(owner,text,"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}

		private static string GetText(ApiFieldsChangedException ex,Func<string,JsonNode?,string?>? funcGetText,string? entered) {
			string text=B.Lans.g(LAN,"Somebody else changed this while it was open here. Stored now:")+"\r\n\r\n"
				+string.Join("\r\n",ex.Stored.Select(x => GetLine(x.Key,funcGetText?.Invoke(x.Key,x.Value)??GetValue(x.Key,x.Value))));
			if(entered!=null) {
				text+="\r\n\r\n"+B.Lans.g(LAN,"You entered:")+"\r\n\r\n"+entered;
			}
			return text+"\r\n\r\n"+B.Lans.g(LAN,"Replace it with what you entered?");
		}

		private static string GetLine(string name,string value) {
			string words=B.Lans.g(LAN,_dictWords.TryGetValue(name,out string? wordsOwn) ? wordsOwn : GetWords(name));
			return value=="" ? words : words+": "+value;
		}

		///<summary>"HidePayment": "Hide payment". "Tab#3", one of several: "Tab".</summary>
		private static string GetWords(string name) {
			string words=Regex.Replace(name.Split('#')[0].TrimEnd('_'),"(?<=[a-z])(?=[A-Z])"," ").ToLowerInvariant();
			return char.ToUpperInvariant(words[0])+words.Substring(1);
		}

		///<summary>The Auto Ortho setup's fee when the plan's own is used, which is stored as -1: "Use Default Fee ($150.00)". Null for anything else.</summary>
		public static string? GetTextOfOrthoFee(string name,JsonNode? jsonNode,double feeDefault) {
			if(name!=nameof(B.PatPlan.OrthoAutoFeeBilledOverride) || jsonNode?.GetValueKind()!=JsonValueKind.Number || GetNumber(jsonNode)!=-1) {
				return null;
			}
			return B.Lans.g("FormOrthoPat","Use Default Fee")+" ("+feeDefault.ToStringNetFx("c")+")";
		}

		private static double GetNumber(JsonNode jsonNode) {
			return JsonSerializer.Deserialize<double>(jsonNode.ToJsonString());
		}

		///<summary>"" for a value that says nothing without its name, such as the number of a record.</summary>
		private static string GetValue(string name,JsonNode? jsonNode) {
			switch(jsonNode?.GetValueKind()??JsonValueKind.Null) {
				case JsonValueKind.Null:
					return B.Lans.g(LAN,"(none)");
				case JsonValueKind.True:
					return B.Lans.g(LAN,"Yes");
				case JsonValueKind.False:
					return B.Lans.g(LAN,"No");
				case JsonValueKind.String:
					string text=JsonSerializer.Deserialize<string>(jsonNode!.ToJsonString())!;
					if(DateTime.TryParseExact(text,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out DateTime date)) {
						return date.ToShortDateString();
					}
					return text=="" ? B.Lans.g(LAN,"(none)") : text.Length>LENGTH_VALUE_MAX ? text.Substring(0,LENGTH_VALUE_MAX)+"..." : text;
				case JsonValueKind.Number when _arrayAmounts.Contains(name):
					double amount=GetNumber(jsonNode!);
					return name==nameof(B.Recall.DisableUntilBalance) && amount==0 ? B.Lans.g(LAN,"(none)") : amount.ToStringNetFx("c");//Edit Recall shows no balance as an empty box
				default:
					return "";
			}
		}
	}
}
