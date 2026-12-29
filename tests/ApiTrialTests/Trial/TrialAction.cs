// One action of the trial, written once and run on both sides (docs/specs/api-trial.md, section 3; README.md: how to add one).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	///<summary>What an action knows on its side: the keys of the rows it arranged, by a name of its own, and what it says.</summary>
	public sealed class TrialContext {
		///<summary>Set by Arrange. Read, Between and Act get their rows from the database by these keys, as a window does; nothing else crosses from one to the next but Kept.</summary>
		public Dictionary<string,long> Keys { get; set; }=new Dictionary<string,long>(StringComparer.Ordinal);
		///<summary>The old kind of row the action runs on (KindsOf), "" for a new one.</summary>
		public string Kind { get; set; }="";
		///<summary>Another person is at work at the same moment: a sum that is read now may be of a save that is half through, so what stands is said and checked by SayAfter alone.</summary>
		public bool IsOneOfTwo { get; set; }
		///<summary>What Read holds until Act, as an open window does.</summary>
		public Dictionary<string,object> Kept { get; }=new Dictionary<string,object>(StringComparer.Ordinal);
		public List<string> Said { get; }=new List<string>();
		private string _folder="";
		private readonly string _folderOfSide;

		///<summary>folderOfSide: where Folder is made.</summary>
		public TrialContext(string folderOfSide="") {
			_folderOfSide=folderOfSide;
		}

		///<summary>An empty folder of this action and this side, for a file to import or one that is exported; made when it is first asked for, gone after the action. In what is said it
		///is "(folder)".</summary>
		public string Folder {
			get {
				if(_folder=="") {
					_folder=Path.Combine(_folderOfSide=="" ? throw new InvalidOperationException("Only a side's process has folders.") : _folderOfSide,"action-"+Guid.NewGuid().ToString("N").Substring(0,8));
					Directory.CreateDirectory(_folder);
				}
				return _folder;
			}
		}

		public void DeleteFolder() {
			if(_folder!="") {
				Directory.Delete(_folder,recursive:true);
				_folder="";
			}
		}

		///<summary>folderImages: the side's image folder, "" for none; what is in it is said without the folder, which is another one on the other side.</summary>
		public string WithoutFolder(string said,string folderImages="") {
			if(_folder!="") {
				said=said.Replace(_folder,"(folder)",StringComparison.OrdinalIgnoreCase);
			}
			folderImages=folderImages.TrimEnd('\\','/');
			return folderImages=="" ? said : said.Replace(folderImages,"(images)",StringComparison.OrdinalIgnoreCase).Replace(folderImages.Replace('\\','/'),"(images)",StringComparison.OrdinalIgnoreCase);
		}
		///<summary>The answer to a message box that has these words; Yes or OK to any other.</summary>
		public Dictionary<string,DialogResult> Answers { get; }=new Dictionary<string,DialogResult>(StringComparer.Ordinal);
		///<summary>What to do in a window that the action opens, by the name of its class; any other is closed. It is closed after this, too.</summary>
		public Dictionary<string,Action<Form>> Windows { get; }=new Dictionary<string,Action<Form>>(StringComparer.Ordinal);

		///<summary>What staff would see: the answer of the call, the object as it is in memory afterwards, a message or question.</summary>
		public void Say(string what,object? value) {
			Said.Add(what+": "+Convert.ToString(value,CultureInfo.InvariantCulture));
		}

		///<summary>The key of a row, which may be another number on the other side.</summary>
		public void SayKey(string what,string table,long key) {
			Said.Add(what+": {"+table+":"+key.ToString(CultureInfo.InvariantCulture)+"}");
		}
	}

	public sealed class TrialAction {
		///<summary>In the words of the front desk; it names the action in Allowed/*.tsv and in the result.</summary>
		public string Name { get; }
		///<summary>Who does it (TrialUser).</summary>
		public string User { get; set; }=TrialUser.Usual;
		///<summary>A table: the action runs once for each of its old rows that the start has by name (openpms_trial_row), with x.Keys[KindsOf] and x.Kind. "" for an action that arranges
		///its own rows.</summary>
		public string KindsOf { get; set; }="";
		///<summary>Of those old rows, the keys of the ones it cannot run on, and why: the report has them as skipped.</summary>
		public Dictionary<long,string> RowsLeftOut { get; }=new Dictionary<long,string>();
		///<summary>What the window asks before the action, None when it asks nothing.</summary>
		public EnumPermType Permission { get; set; }=EnumPermType.None;
		///<summary>The date the window asks for, in days before today: a permission can end some days after the date of the row.</summary>
		public int DaysAgo { get; set; }
		///<summary>What the window before it asks besides: a time card of somebody else opens no clock event without Edit All Time Cards.</summary>
		public EnumPermType PermissionBefore { get; set; }=EnumPermType.None;
		///<summary>Why no row and no file changes on either side, for an action whose point that is (a Cancel, a refusal of the window, a question to the API). Without it such an action is a
		///problem of the run: two sides that do nothing are always the same.</summary>
		public string ChangesNothing { get; set; }="";
		///<summary>Makes the rows, always direct, so that both sides start alike. The same values on both sides: no random names, days counted from today.</summary>
		public Action<TrialContext> Arrange { get; }
		///<summary>What the window reads when it opens, when somebody changes something after that (Between).</summary>
		public Action<TrialContext>? Read { get; set; }
		///<summary>Somebody else's change, always direct.</summary>
		public Action<TrialContext>? Between { get; set; }
		public Action<TrialContext> Act { get; set; }
		///<summary>Always direct, before the save is sent by who may not do it: the row as it was before the action. For a permission that is asked only when a value changes, because the
		///same values once more change nothing, and nobody has to refuse them; and for a deleted row whose own date or employee decides, which nobody finds any more.</summary>
		public Action<TrialContext>? ChangeBack { get; set; }
		///<summary>Operations that anybody may send as this action sends them, though not in every form: a task's history, a commlog that the program itself makes. The specification says so. Who
		///has not the action's permission need not be refused them. What anybody may send always is in the table of RequestRecorder.</summary>
		public IReadOnlyCollection<string> OpenToAnybody { get; set; }=Array.Empty<string>();

		public TrialAction(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			Name=name;
			Arrange=arrange;
			Act=act;
		}

		///<summary>An action that names no permission is reached through its module only, which asks for its own. Not so what only an administrator does:
		///setup has a permission, and the action has to say which.</summary>
		public static Func<TrialAction,TrialAction> In(EnumPermType module) {
			return x => {
				x.Permission=x.Permission==EnumPermType.None && x.User!=TrialUser.Administrator ? module : x.Permission;
				return x;
			};
		}
	}

	///<summary>Two actions at once (docs/specs/api-trial.md, 4.8). The direct side does them one after the other in both orders; the routed side, at the same time from two
	///computers, must end as one of the two.</summary>
	public sealed class TrialRace {
		public string Name { get; }
		public string User { get; set; }=TrialUser.Usual;
		///<summary>What the window asks before the action.</summary>
		public EnumPermType Permission { get; set; }=EnumPermType.None;
		public Action<TrialContext> Arrange { get; }
		public Action<TrialContext> First { get; }
		public Action<TrialContext> Second { get; }
		///<summary>Says the state both must agree on: balances, statuses, how many rows. No keys, and no texts that name the order.</summary>
		public Action<TrialContext> SayAfter { get; }
		///<summary>Of the two themselves only a refusal and how a window closed counts: what a window shows depends on how far the other one was when it read, and neither order has that.</summary>
		public bool IsSaidAfterOnly { get; set; }
		///<summary>The operations at which the two wait for each other, one of the first person and one of the second; none for the first save of each, whatever it is.</summary>
		public string[] MeetAt { get; set; }=new string[0];
		///<summary>With MeetAt: the first person's save goes out when the second one asks for this operation for the TimesAsked-th time, and the second one goes on when the save is answered. So the save
		///stands between what the second one's program has read already and what it reads now, in every round. The second one's next request must be the one of MeetAt, or the pair did not meet.</summary>
		public string SavedBefore { get; set; }="";
		public int TimesAsked { get; set; }=1;

		public TrialRace(string name,Action<TrialContext> arrange,Action<TrialContext> first,Action<TrialContext> second,Action<TrialContext> sayAfter) {
			Name=name;
			Arrange=arrange;
			First=first;
			Second=second;
			SayAfter=sayAfter;
		}
	}

	///<summary>The users of the start, by name (tools/ApiTrial/README.md).</summary>
	public static class TrialUser {
		public const string Administrator="trial.admin";
		public const string FrontDesk="trial.frontdesk";
		///<summary>Who does an action that names nobody.</summary>
		public const string Usual=FrontDesk;
		///<summary>May sign in and nothing else.</summary>
		public const string NoPermission="trial.nopermission";
		///<summary>The front desk's permissions, each for changes of the last days only.</summary>
		public const string LimitedInDays="trial.dayslimit";
		///<summary>As the front desk, for one clinic only.</summary>
		public const string OneClinic="trial.oneclinic";
		///<summary>No user of the start: for a run of refusals only (RefusalRights), trial.nopermission with every right but those that the specification names for the operation tried.</summary>
		public const string AllButNamed="trial.allbutnamed";
		public static readonly string[] All=new[] { NoPermission,FrontDesk,LimitedInDays,OneClinic,Administrator };
	}
}
