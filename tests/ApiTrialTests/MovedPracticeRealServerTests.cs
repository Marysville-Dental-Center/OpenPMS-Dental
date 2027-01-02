// The first start after a practice has moved to the OpenPMS API (docs/specs/move-an-existing-practice.md): the program itself, without a database, against the service on the moved practice, for an administrator and for
// the front desk. First what the move must not lose, held against the numbers of the practice before. Synthetic data only; the kit's next reset undoes what is saved here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ApiTrialTests.Windows;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Clinical;

namespace ApiTrialTests {
	///<summary>Runs when OPMS_API_TRIAL names the kit's settings file and OPMS_TRIAL_MOVED the folder with source-numbers.tsv, and then alone in its process: it connects the program itself. With OPMS_API_TRIAL_RESET the
	///kit is put back before each user; without it the saves of the first stay.</summary>
	[TestClass]
	[DoNotParallelize]
	public class MovedPracticeRealServerTests {
		///<summary>The folder with source-numbers.tsv: what practice-numbers.sql says of the practice before its move.</summary>
		public const string VARIABLE_FOLDER="OPMS_TRIAL_MOVED";
		public const string FILE_NUMBERS="source-numbers.tsv";
		private const int MINUTES_A_USER=30;
		private static readonly string[] _arrayUsers={ TrialUser.Administrator,TrialUser.FrontDesk };
		///<summary>The module of each click, all of which have to be done: the four modules read, and one save in each. Manage's is a task.</summary>
		private static readonly string[] _arrayClicks={ ClickRun.CLICK_START,"Module opened: Appointments","Module opened: Chart","Module opened: Account","Module opened: Manage",
			"Edit Appointment saved","Edit Procedure saved","New Payment saved","A task saved" };
		public TestContext TestContext { get; set; }=null!;

		[TestMethod]
		[TestCategory("ApiTrialRouted")]
		public void AMovedPractice_HasLostNothing_AndItsFirstTwoUsersCanWork() {
			TrialSettings? trialSettings=TrialSettings.ReadFromVariable();
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(trialSettings==null || folder=="") {
				Assert.Inconclusive("API trial, a moved practice: NOT RUN. It needs "+TrialSettings.VARIABLE_FILE+", and "+VARIABLE_FOLDER+" with the folder of "+FILE_NUMBERS+".");
			}
			List<string> listProblems=new List<string>();
			Dictionary<string,string> dictSource=ReadNumbers(File.ReadAllLines(Path.Combine(folder,FILE_NUMBERS)));
			TrialGuard.CheckDatabase(trialSettings!.DatabaseRouted);
			Reset(trialSettings);
			TrialGuard.CheckNothingGetsOut(trialSettings.DatabaseRouted);
			listProblems.AddRange(Compare(dictSource,ReadNumbers(trialSettings.DatabaseRouted)));
			listProblems.AddRange(AskService(trialSettings,dictSource));
			foreach(string userName in _arrayUsers) {
				if(userName!=_arrayUsers[0]) {
					Reset(trialSettings);
				}
				listProblems.AddRange(Work(trialSettings,userName));
			}
			Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
		}

		private static void Reset(TrialSettings trialSettings) {
			if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_RESET))) {
				new KitPair(trialSettings).Dispose();
			}
		}

		#region What the move must not lose
		internal static Dictionary<string,string> ReadNumbers(IEnumerable<string> lines) {
			return lines.Where(x => x!="").Select(x => x.Split('\t')).ToDictionary(x => x[0],x => x[1],StringComparer.Ordinal);
		}

		internal static Dictionary<string,string> ReadNumbers(TrialDatabaseAddress trialDatabaseAddress) {
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand(File.ReadAllText(RepoFile.Find("tests","ApiTrialTests","Moved","practice-numbers.sql")),mySqlConnection);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			Dictionary<string,string> dictNumbers=new Dictionary<string,string>(StringComparer.Ordinal);
			while(mySqlDataReader.Read()) {
				dictNumbers.Add(mySqlDataReader.GetString(0),mySqlDataReader.GetString(1));
			}
			return dictNumbers;
		}

		///<summary>One line for each number that is another one, missing or new.</summary>
		internal static List<string> Compare(Dictionary<string,string> dictSource,Dictionary<string,string> dictMoved) {
			if(dictSource.Count==0) {
				return new List<string> { "The practice before the move has no numbers: nothing would be compared." };
			}
			return dictSource.Keys.Union(dictMoved.Keys,StringComparer.Ordinal).OrderBy(x => x,StringComparer.Ordinal)
				.Select(x => (name:x,source:dictSource.GetValueOrDefault(x,"(none)"),moved:dictMoved.GetValueOrDefault(x,"(none)")))
				.Where(x => x.source!=x.moved).Select(x => "The moved practice, "+x.name+": "+x.moved+", before the move "+x.source).ToList();
		}

		///<summary>The numbers of the families again, as the service answers them to each of the two users: the Account, the appointments and the Chart.</summary>
		private List<string> AskService(TrialSettings trialSettings,Dictionary<string,string> dictSource) {
			List<string> listProblems=new List<string>();
			TrialDatabaseAddress address=trialSettings.DatabaseRouted;
			TrialCulture.Set();
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			try {
				new DataConnection().SetDb(address.Host+":"+address.Port.ToString(CultureInfo.InvariantCulture),address.Name,address.User,address.Password,"","",DatabaseType.MySql,true,
					address.Port==DevDbTls.PORT ? DevDbTls.GetSslCa(address.Host) : "");
				Security.CurComputerName="MOVED-TRIAL";
				RoutedConnection.Connect(trialSettings,(ApiArea[])Enum.GetValues(typeof(ApiArea)));
				foreach(string userName in _arrayUsers) {
					Userod? userod=null;
					RoutedConnection.Arrange(() => userod=Userods.GetUserByName(userName,false));
					if(userod==null) {
						listProblems.Add("The moved practice has no user "+userName+".");
						continue;
					}
					Security.CurUser=userod;
					ApiConnection.NoteSignIn(userod,ApiAuthMethod.Password);
					SystemCapabilities systemCapabilities=ApiConnection.GetCapabilitiesOpening()!;
					TestContext.WriteLine(userName+" signed in. Server: "+systemCapabilities.Implementation+" "+systemCapabilities.Version+", API "+systemCapabilities.ApiVersion);
					int countFamilies=0;
					foreach(string name in dictSource.Keys.Where(x => x.EndsWith(", balance",StringComparison.Ordinal))) {
						long guarantor=long.Parse(name.Split(' ',',')[1],CultureInfo.InvariantCulture);
						Dictionary<string,string> dictFamily=dictSource.Where(x => x.Key.StartsWith("family "+guarantor+",",StringComparison.Ordinal) && !x.Key.EndsWith(", claims",StringComparison.Ordinal))
							.ToDictionary(x => x.Key,x => x.Value,StringComparer.Ordinal);
						listProblems.AddRange(Compare(dictFamily,AskFamily(guarantor)).Select(x => userName+", from the service: "+x));
						countFamilies++;
					}
					TestContext.WriteLine(countFamilies+" families compared");
					if(countFamilies==0) {
						listProblems.Add("No family was compared.");
					}
				}
			}
			finally {
				ApiConnection.TransportOverride=null;
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			return listProblems;
		}

		private static Dictionary<string,string> AskFamily(long guarantor) {
			AccountModuleData accountModuleData=AccountModuleReads.Read(new AccountModuleQuestion(guarantor,isFamily:true));
			List<Patient> listPatients=accountModuleData.LoadData.Fam.ListPats.ToList();
			int countAppointments=0;
			int countCompleted=0;
			foreach(Patient patient in listPatients) {
				countAppointments+=AppointmentsOfPatient.Read(patient.PatNum)?.ListApptOthers.Count??0;
				ChartModuleQuestion chartModuleQuestion=new ChartModuleQuestion(patient.PatNum,ChartModuleParts.ProgressNotes);
				ChartModuleData chartModuleData=new ChartModuleData(chartModuleQuestion,AppointmentCalls.Send<System.Text.Json.Nodes.JsonObject>(chartModuleQuestion.MakeCall()).Value!);
				chartModuleData=System.Threading.Tasks.Task.Run(() => new ChartOlderReads().ReadAllAsync(chartModuleData,System.Threading.CancellationToken.None)).GetAwaiter().GetResult();
				countCompleted+=chartModuleData.ListRows.Count(x => x.PatNum==patient.PatNum && x.Row.Procedure!=null
					&& ChartRow.ToNumber<ProcStat>(x.Row.Procedure.ProcStatus,nameof(ProcStat))==(int)ProcStat.C);
			}
			string family="family "+guarantor.ToString(CultureInfo.InvariantCulture)+", ";
			return new Dictionary<string,string>(StringComparer.Ordinal) {
				[family+"members"]=listPatients.Count.ToString(CultureInfo.InvariantCulture),
				[family+"appointments"]=countAppointments.ToString(CultureInfo.InvariantCulture),
				[family+"completed procedures"]=countCompleted.ToString(CultureInfo.InvariantCulture),
				[family+"balance"]=accountModuleData.Aging.BalTotal.ToString("0.00",CultureInfo.InvariantCulture),
			};
		}
		#endregion What the move must not lose

		#region The first start
		///<summary>The program starts without a database, the user signs in, goes through the modules and saves.</summary>
		private List<string> Work(TrialSettings trialSettings,string userName) {
			string folder=Path.Combine(TrialResult.GetFolder(),"moved-practice-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+userName);
			Dictionary<string,string> dictBefore=ReadSaved(trialSettings.DatabaseRouted,userName);
			WindowRun windowRun=new WindowRun(trialSettings.DatabaseRouted,Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE)!,folder,DateTime.Now.AddMinutes(MINUTES_A_USER)) {
				UserName=userName,IsWithoutDatabase=true };
			ClickTable clickTable=windowRun.RunClicks(rounds:1);
			TestContext.WriteLine("Written to "+clickTable.Write(folder,userName));
			TestContext.WriteLine(clickTable.ToString());
			List<string> listProblems=new List<string>();
			if(windowRun.Ended!="") {
				listProblems.Add("The program ended before the end: "+windowRun.Ended);
			}
			foreach(string click in _arrayClicks) {
				ClickRow clickRow=clickTable.Rows.Single(x => x.Counted.Click==click);
				string problems=string.Join("; ",clickRow.Problems.Where(x => !x.StartsWith("says: ",StringComparison.Ordinal)));
				if(clickRow.Done.Count==0 || problems!="") {
					listProblems.Add(click+": "+string.Join("; ",clickRow.Problems));
				}
			}
			Dictionary<string,string> dictAfter=ReadSaved(trialSettings.DatabaseRouted,userName);
			listProblems.AddRange(dictBefore.Keys.Where(x => dictBefore[x]==dictAfter[x]).Select(x => "Nothing of it is in the database: "+x));
			return listProblems.Select(x => userName+": "+x).ToList();
		}

		///<summary>What the four saves leave in the database (ClickRun writes "Sample note" and the time).</summary>
		private static Dictionary<string,string> ReadSaved(TrialDatabaseAddress trialDatabaseAddress,string userName) {
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SET SESSION group_concat_max_len=1000000;"
				+"SELECT 'the note of an appointment',COALESCE(GROUP_CONCAT(AptNum,' ',Note ORDER BY AptNum),'') FROM appointment WHERE Note LIKE 'Sample note%'"
				+" UNION ALL SELECT 'the note of a procedure, signed in as this user',COALESCE(GROUP_CONCAT(ProcNoteNum,' ',Note ORDER BY ProcNoteNum),'') FROM procnote WHERE Note LIKE '%Sample note%'"
				+" AND UserNum=(SELECT MIN(UserNum) FROM userod WHERE UserName=@name)"
				+" UNION ALL SELECT 'a payment',CAST(COUNT(*) AS CHAR) FROM payment"
				+" UNION ALL SELECT 'the text of a task',COALESCE(GROUP_CONCAT(TaskNum,' ',Descript ORDER BY TaskNum),'') FROM task WHERE Descript LIKE 'Sample note%'",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@name",userName);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			Dictionary<string,string> dictSaved=new Dictionary<string,string>(StringComparer.Ordinal);
			while(mySqlDataReader.Read()) {
				dictSaved.Add(mySqlDataReader.GetString(0),mySqlDataReader.GetString(1));
			}
			return dictSaved;
		}
		#endregion The first start
	}

	///<summary>The numbers and their comparison, without a service.</summary>
	[TestClass]
	[DoNotParallelize]
	public class MovedPracticeNumbersTests {
		///<summary>The harness's own two databases are of one start. The query runs through the program's connector here, not only through a plain client.</summary>
		[TestMethod]
		public void TheNumbersOfAPractice_AreRead_AndAreThoseOfItsCopy() {
			if(ScratchPair.GetSkipReason() is string reason) {
				Assert.Inconclusive("API trial, a moved practice: NOT RUN. "+reason);
			}
			using ScratchPair scratchPair=new ScratchPair();
			Dictionary<string,string> dictNumbers=MovedPracticeRealServerTests.ReadNumbers(scratchPair.AddressA);
			Assert.IsTrue(dictNumbers.ContainsKey("patients, status 0") && dictNumbers.ContainsKey("payments") && dictNumbers.Keys.Any(x => x.EndsWith(", balance",StringComparison.Ordinal)),string.Join("; ",dictNumbers));
			Assert.AreEqual("",string.Join("\r\n",MovedPracticeRealServerTests.Compare(dictNumbers,MovedPracticeRealServerTests.ReadNumbers(scratchPair.AddressB))));
		}

		[TestMethod]
		public void ANumberThatIsAnother_Missing_OrNew_IsNamed() {
			Dictionary<string,string> dictSource=MovedPracticeRealServerTests.ReadNumbers(new[] { "payments\t5","family 1, balance\t108.00","claims\t2","" });
			Assert.AreEqual(0,MovedPracticeRealServerTests.Compare(dictSource,dictSource).Count);
			CollectionAssert.AreEqual(new[] { "The moved practice, claims: (none), before the move 2","The moved practice, family 1, balance: 107.99, before the move 108.00","The moved practice, tasks: 1, before the move (none)" },
				MovedPracticeRealServerTests.Compare(dictSource,MovedPracticeRealServerTests.ReadNumbers(new[] { "payments\t5","family 1, balance\t107.99","tasks\t1" })));
			Assert.AreEqual(1,MovedPracticeRealServerTests.Compare(new Dictionary<string,string>(),new Dictionary<string,string>()).Count,"no numbers are no proof");
		}
	}
}
