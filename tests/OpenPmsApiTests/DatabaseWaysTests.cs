// ONE-PATH (docs/specs/one-path-plan.md): the rule that nobody new calls a method that asks the database, and the measure of what is left of it. The compiled program is read, not run: what its start
// can reach when every switch says "through the OpenPMS API", as at a practice. DatabaseWays.tsv has each class with the methods that it calls and that ask the database; it only gets shorter. A call
// behind a switch is not in it, so the way out of the list is a reader that asks the switch, or the end of the old way.
// Each switch has one value here: claims go out through the program's own connections, the server serves everything, and nothing of a patient is hidden from the user. Not seen: what is found by its
// name (reflection, plug-ins), new T() and other type arguments, the static fields of a class of which nothing else is used, and an override that .NET calls when a class of the program between
// overrides it too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests.DatabasePaths;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DatabaseWaysTests {
		///<summary>Set to 1 to write the list anew.</summary>
		private const string ENV_WRITE="OPMS_WRITE_DATABASE_WAYS";
		private const string BUSINESS="OpenPmsDentalBusiness.";
		private static readonly string[] _arrayUi=new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalGraph","ImagingCapture","RdlViewer" };
		private static readonly string[] _arrayOther=new[] { "RdlEngine","OpenPmsDentalBusiness","CodeBase","DataConnectionBase","OpenPmsDentalStorage","SparksToothChart" };
		///<summary>Where a connection is opened.</summary>
		private static readonly string[] _arrayEnds=new[] { "DataConnectionBase.DataConnection.OpenCon","DataConnectionBase.DbConnectionSecurity.NewMySqlConnection",
			"DataConnectionBase.DbConnectionSecurity.NewMySqlConnectionWithoutPooling" };
		///<summary>Of OpenPmsDentalBusiness. Yes: the areas are the API's, the server serves them, people sign in with Windows accounts, and the program sends claims through its own connections.</summary>
		private static readonly string[] _arrayYes=(
			"Api.ApiRouting.IsReadOn Api.ApiLists.IsOn DomainLogin.get_IsWindowsAccountsOnly Api.StartWithoutDatabase.get_IsOn ClaimsLegacySetting.IsKeptByApi ClaimsLegacySetting.IsLegacyOn "
			+"Api.ApiClaims.IsClaimsAreaServed Api.ApiClaims.IsClaimsAreaServedKept Api.AppointmentsArea.AppointmentCalls.IsOn Api.AppointmentsArea.AppointmentCalls.IsRouted "
			+"Api.AppointmentsArea.AppointmentCalls.IsPlainReadOn Api.InsuranceSetup.InsuranceCalls.IsOn Api.InsuranceSetup.InsuranceCalls.IsRouted Api.InsuranceSetup.InsuranceCalls.IsYearlyMaximumKept "
			+"Api.PatientsArea.PatientCalls.IsRouted Api.PreferencesArea.PreferenceSave.IsApis Api.SecurityArea.SecurityCalls.IsOn Api.SecurityArea.SecurityCalls.IsOnForPasswords "
			+"Api.ReportsArea.ReportRuns.IsByApi Api.ReportsArea.ReportLists.IsByApi Api.Procs.ProcedureMaintenance.IsRouted Api.Clinical.ClinicalMaintenance.IsRouted "
			+"Api.InsuranceSetup.InsuranceMaintenance.IsFixRouted Api.PatientsArea.PatientImports.IsMaintenanceRouted Api.AppointmentsArea.AppointmentMaintenance.IsRouted Api.Ledger.LedgerMaintenance.IsRouted "
			+"Api.SecurityArea.SecurityMaintenance.IsRouted Api.ApiRouting.IsFeatureServed Api.ApiRouting.IsServed Api.ApiRouting.IsAreaServed Api.ApiRouting.IsApiVersionSupported "
			+"Api.ApiClaims.IsProgramSendingForApi Api.ProviderMergeApi.IsOn DisplayFields.IsSavedByApi").Split(' ');
		///<summary>No, none or null: no test's own way, no debug build, no Middle Tier, no eClinicalWorks, no HL7 messages.</summary>
		private static readonly string[] _arrayNo=(
			"RemotingClient.get_MiddleTierRole Api.ApiRouting.get_FuncIsRoutedOverride Api.ApiRouting.get_FuncIsReadRoutedOverride Api.PatientsArea.PatientCalls.get_IsKeptDirect "
			+"Api.InsuranceSetup.InsuranceCalls.get_IsKeptDirect Api.PatientsArea.PatientRows.IsSomethingHidden Api.PatientsArea.PatientCalls.IsDirect Api.PreferencesArea.PreferenceSave.get_IsOtherProgram "
			+"Api.ApiClaims.IsSendingTheApisKept HL7Defs.IsExistingHL7Enabled HL7Msgs.IsToBeSent Programs.UsingEcwTightOrFullMode Programs.UsingEcwTightMode Programs.UsingEcwFullMode").Split(' ');
		///<summary>Stand for the two lists of areas, where the program looks into them itself.</summary>
		private const int LIST_SAVED=1001;
		private const int LIST_READ=1002;
		private const string CONTAINS="System.Linq.Enumerable.Contains";
		///<summary>Questions of one window or one area, by their names: yes.</summary>
		private static readonly Regex _regexYes=new Regex(@"^OpenPmsDental(Business)?\..*\.(Is\w*Served(Kept|Here)?|IsFromApi|get_IsEntryLeftToApi|IsMaintenanceRouted|IsCheckRouted|IsFixRouted)$|Maintenance\.IsRouted$");

		///<summary>Fields that keep the answer of a switch.</summary>
		private static readonly Regex _regexFields=new Regex(@"::(\w*(Api|Serve|Routed|LeftTo)\w*|<IsInMemory>k__BackingField)$");

		private static Dictionary<string,Func<KnownValue[],KnownValue>> GetSwitches(ProgramCode programCode) {
			Dictionary<string,Func<KnownValue[],KnownValue>> dictSwitches=new Dictionary<string,Func<KnownValue[],KnownValue>>(StringComparer.Ordinal);
			void Add(IEnumerable<string> enumerableNames,Func<KnownValue[],KnownValue> funcAnswer) {
				foreach(string name in enumerableNames) {
					dictSwitches.TryAdd(name,funcAnswer);
				}
			}
			KnownValue Contains(IReadOnlyList<ApiArea> listAreas,KnownValue area) {
				return KnownValue.Of(!area.IsKnown || listAreas.Contains((ApiArea)area.Number));//which one is not known: nearly all are
			}
			Add(new[] { BUSINESS+"Api.ApiRouting.IsRouted" },x => Contains(ApiRouting.AreasOfRelease,x[0]));
			Add(new[] { BUSINESS+"Api.ApiRouting.IsReadRouted",BUSINESS+"Api.ApiRouting.IsReadInThisBuild" },x => Contains(ApiRouting.AreasReadOfRelease,x[0]));
			Add(new[] { BUSINESS+"Api.ApiRouting.get_AreasInThisBuild" },x => KnownValue.Of(LIST_SAVED));
			Add(new[] { BUSINESS+"Api.ApiRouting.get_AreasReadInThisBuild" },x => KnownValue.Of(LIST_READ));
			Add(new[] { CONTAINS },x => x[0].Equals(KnownValue.Of(LIST_SAVED)) ? Contains(ApiRouting.AreasOfRelease,x[1]) : x[0].Equals(KnownValue.Of(LIST_READ)) ? Contains(ApiRouting.AreasReadOfRelease,x[1]) : default);
			Add(_arrayYes.Select(x => BUSINESS+x),x => KnownValue.Of(true));
			Add(_arrayNo.Select(x => BUSINESS+x).Append("CodeBase.ODBuild.IsDebug"),x => KnownValue.Of(false));
			Add(new[] { BUSINESS+"ClaimsLegacySetting.GetOwner",BUSINESS+"ClaimsLegacySetting.TryGetOwner" },x => KnownValue.Of((int)OpenPmsDentalBusiness.ClaimsAreaOwner.ApiProgramSends));
			Add(programCode.ListMethods.Where(x => x.IsBool && _regexYes.IsMatch(x.FullName)).Select(x => x.FullName),x => KnownValue.Of(true));
			HashSet<string> hashSetNames=programCode.ListMethods.Select(x => x.FullName).ToHashSet(StringComparer.Ordinal);
			Assert.AreEqual("",string.Join(", ",dictSwitches.Keys.Concat(_arrayEnds).Where(x => x!=CONTAINS && !hashSetNames.Contains(x))),"Not in the program any more: take it out of this test.");
			return dictSwitches;
		}

		[TestMethod]
		public void WhoAsksTheDatabase_IsExactlyThoseOfTheList_WhichOnlyGetsShorter() {
			if(typeof(OpenPmsDental.FormOpenDental).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled!=true) {
				Assert.Inconclusive("Only for a Debug build: in a Release build the asynchronous methods are made another way, and most would not be reached.");
			}
			ProgramCode programCode=ProgramCode.Read(AppContext.BaseDirectory,_arrayUi,_arrayOther);
			new KnownValues(programCode,GetSwitches(programCode),_regexFields.IsMatch).FindAll();
			//CheckDirect refuses a save that goes past the OpenPMS API: who comes to it is a fault as well.
			DatabaseWays databaseWays=new DatabaseWays(programCode,_arrayEnds.Concat(programCode.ListMethods.Where(x => x.Name=="CheckDirect").Select(x => x.FullName)));
			databaseWays.ReachFrom("OpenPmsDental.ProgramEntry.Main");
			int countReached=programCode.ListMethods.Count(x => x.IsReached);
			Assert.IsTrue(countReached>80000,"Only "+countReached+" methods were reached from the start: the program was not read as a whole.");
			foreach(string name in new[] { "OpenPmsDental.CtrlCrm.RefreshShown","OpenPmsDental.FormClaimEdit.butSave_Click" }) {
				Assert.IsTrue(programCode.ListMethods.Any(x => x.FullName==name && x.IsReached),name+" was not reached, and is in the program.");
			}
			Check(databaseWays.GetCallsOfAskers());
		}

		///<summary>The same, for a little program in this file.</summary>
		[TestMethod]
		public void AMadeUpCall_IsFound_UnlessASwitchStandsBeforeIt() {
			string Find(bool isOn) {
				ProgramCode programCode=ProgramCode.Read(AppContext.BaseDirectory,new[] { "OpenPmsApiTests" },new string[0]);
				string made=typeof(MadeUpProgram).FullName!.Replace('+','/');
				new KnownValues(programCode,new Dictionary<string,Func<KnownValue[],KnownValue>> { [made+".IsOn"]=x => KnownValue.Of(isOn) },x => false).FindAll();
				DatabaseWays databaseWays=new DatabaseWays(programCode,new[] { made+"/Connection.Open" });
				databaseWays.ReachFrom(made+".Begin");
				return string.Join(", ",databaseWays.GetCallsOfAskers().Select(x => (x.caller+" > "+x.asker).Replace("DatabaseWaysTests/MadeUpProgram/","").Replace("DatabaseWaysTests/","")).OrderBy(x => x,StringComparer.Ordinal));
			}
			Assert.AreEqual("InClick.Press > Reader.GetByName, MadeUpProgram.AfterAWhile > Reader.GetByName, MadeUpProgram.Once > Reader.GetAll",Find(isOn:true));
			Assert.AreEqual("InClick.Press > Reader.GetByName, MadeUpProgram.AfterAWhile > Reader.GetByName, MadeUpProgram.Once > Reader.GetAll, MadeUpProgram.WhenOff > Reader.GetAll",Find(isOn:false));
		}

		#region The little program, never run
		internal static class MadeUpProgram {
			internal static class Connection {
				public static void Open() { }
			}

			internal static class Reader {
				public static int GetAll() {
					Connection.Open();
					return 1;
				}

				public static int GetByName() {
					Connection.Open();
					return 1;
				}

				public static int GetByNobody() {
					Connection.Open();
					return 1;
				}
			}

			internal interface IClick {
				int Press();
			}

			internal sealed class InClick:IClick {
				public int Press() {
					return Reader.GetByName();
				}
			}

			///<summary>Nothing makes one.</summary>
			internal sealed class NeverMade:IClick {
				public int Press() {
					return Reader.GetByNobody();
				}
			}

			public static bool IsOn() {
				return false;
			}

			public static void Begin() {
				IClick click=new InClick();
				click.Press();
				WhenOff();
				AfterAWhile();
				Once();
			}

			private static bool _isLoaded;

			///<summary>The field is only ever set to true, and is false the first time.</summary>
			private static void Once() {
				if(_isLoaded) {
					return;
				}
				_isLoaded=true;
				Reader.GetAll();
			}

			private static int WhenOff() {
				bool isOn=IsOn();
				return isOn ? 0 : Reader.GetAll();
			}

			private static void AfterAWhile() {
				System.Threading.Tasks.Task.Run(() => Reader.GetByName());
			}
		}
		#endregion The little program, never run

		private static void Check(List<(string caller,string asker)> listCalls) {
			string path=Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests","DatabaseWays.tsv");
			string[] arrayLines=File.ReadAllLines(path);
			//Class, a tab, the method that asks; and for the message, where in the class.
			SortedDictionary<string,string> dictNow=new SortedDictionary<string,string>(listCalls.GroupBy(x => x.caller.Split('.')[0]+"\t"+x.asker)
				.ToDictionary(x => x.Key,x => string.Join(", ",x.Select(y => y.caller).Distinct().OrderBy(y => y,StringComparer.Ordinal))),StringComparer.Ordinal);
			if(Environment.GetEnvironmentVariable(ENV_WRITE)=="1") {
				File.WriteAllText(path,string.Join("\r\n",arrayLines.TakeWhile(x => x.StartsWith("#",StringComparison.Ordinal)).Concat(dictNow.Keys))+"\r\n",new UTF8Encoding(false));
				Assert.Inconclusive("Written anew: "+dictNow.Count+" calls of "+dictNow.Keys.Select(x => x.Split('\t')[0]).Distinct().Count()+" classes.");
			}
			HashSet<string> hashSetList=arrayLines.Where(x => x!="" && x[0]!='#').ToHashSet(StringComparer.Ordinal);
			List<string> listProblems=dictNow.Where(x => !hashSetList.Contains(x.Key)).Select(x => "New: "+x.Value+" calls "+x.Key.Split('\t')[1]+", which asks the database. Call a reader that asks the OpenPMS API.").ToList();
			listProblems.AddRange(hashSetList.Where(x => !dictNow.ContainsKey(x)).OrderBy(x => x,StringComparer.Ordinal).Select(x => "Gone: "+x.Replace("\t"," no longer calls ")+". Take its line out of the list."));
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"When this is on purpose, write the list anew with "+ENV_WRITE+"=1 and look at the difference.");
		}
	}
}
