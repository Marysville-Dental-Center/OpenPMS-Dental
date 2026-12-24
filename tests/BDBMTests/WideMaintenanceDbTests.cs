// MA-ROUTE-TASKS, round two (docs/port-notes/MA-ROUTE-TASKS.md, "Checks and tools over every table"): with an area routed the program leaves its tables to the OpenPMS API and
// still does the others, on the scratch database; the API's part is played here. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Crud;
using UnitTestsCore;

namespace BDBMTests {
	[TestClass]
	public class WideMaintenanceDbTests {
		private readonly Func<ApiArea,bool>? _funcIsRoutedWas=ApiRouting.FuncIsRoutedOverride;
		private readonly List<string> _listCalls=new List<string>();
		private WideFix _wideFix=new WideFix();

		[TestInitialize]
		public void Init() {
			BDbmDb.Begin();
			WideMaintenance.FuncRunOverride=(wideArea,checkName) => {
				_listCalls.Add(wideArea.Area+" "+checkName);
				return _wideFix;
			};
		}

		[TestCleanup]
		public void Cleanup() {
			ApiRouting.FuncIsRoutedOverride=_funcIsRoutedWas;
			WideMaintenance.FuncRunOverride=null;
			WideMaintenance.FuncCleanOverride=null;
		}

		private static void Route(params ApiArea[] arrayApiAreas) {
			ApiRouting.FuncIsRoutedOverride=x => arrayApiAreas.Contains(x);
		}

		private static string Scalar(string command) {
			return DataCore.GetTable(command).Rows[0][0].ToString()!;
		}

		private static Commlog NewCommlog(string suffix) {
			return CommlogT.CreateCommlog(BDbmDb.CreatePatient(suffix).PatNum,text:"x");
		}

		[TestMethod]
		public void DatesNoZeros_LeavesTheRoutedTables_AndNamesWhatTheApiLeft() {
			DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix);
			long commlogNum=NewCommlog("WideDates").CommlogNum;
			long aptNum=AppointmentCrud.Insert(new Appointment { AptDateTime=DateTime.Now,Pattern="/XX/" });
			DataCore.NonQ("UPDATE commlog SET CommDateTime='0000-00-00' WHERE CommlogNum="+commlogNum);
			DataCore.NonQ("UPDATE appointment SET AptDateTime='0000-00-00' WHERE AptNum="+aptNum);
			Route(ApiArea.TasksCommlog);
			DatabaseMaintenances.DatesNoZeros(true,DbmMode.Check);
			Assert.AreEqual(0,_listCalls.Count,"it only reads");
			string log=DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix);
			CollectionAssert.AreEqual(new[] { "TasksCommlog DatesNoZeros" },_listCalls);
			StringAssert.Contains(log,"Number of rows with invalid dates fixed: 1\r\n","the appointment's");
			StringAssert.Contains(log,"commlog.CommDateTime: 1 not fixed, left by the OpenPMS API.\r\n");
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM commlog WHERE CommDateTime='0000-00-00'"),"the program does not write it");
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM appointment WHERE AptDateTime='0000-00-00'"));
			WideMaintenance.FuncRunOverride=(wideArea,checkName) => {
				DataCore.NonQ("UPDATE commlog SET CommDateTime='0001-01-01' WHERE CommDateTime='0000-00-00'");
				return new WideFix { NumberFixed=1,Log="its own words" };
			};
			Assert.AreEqual("Number of rows with invalid dates fixed: 1\r\n",DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix));
		}

		[TestMethod]
		public void ClinicNumNegative_LeavesTheRoutedTables_AndSaysARefusal() {
			long aptNum=AppointmentCrud.Insert(new Appointment { AptDateTime=DateTime.Now,Pattern="/XX/",ClinicNum=-1 });
			long patNum=BDbmDb.CreatePatient("WideClinic").PatNum;
			DataCore.NonQ("UPDATE patient SET ClinicNum=-1 WHERE PatNum="+patNum);
			Route(ApiArea.Appointments,ApiArea.TasksCommlog);
			_wideFix=new WideFix { IsRefused=true,Log="not fixed: away\r\n" };
			string log=DatabaseMaintenances.TablesWithClinicNumNegative(false,DbmMode.Fix);
			CollectionAssert.AreEqual(new[] { "Appointments TablesWithClinicNumNegative" },_listCalls,"no text message has one");
			StringAssert.StartsWith(log,"not fixed: away\r\n");
			Assert.AreEqual("-1 0",Scalar("SELECT ClinicNum FROM appointment WHERE AptNum="+aptNum)+" "+Scalar("SELECT ClinicNum FROM patient WHERE PatNum="+patNum));
			Route();
			DatabaseMaintenances.TablesWithClinicNumNegative(false,DbmMode.Fix);
			Assert.AreEqual("0",Scalar("SELECT ClinicNum FROM appointment WHERE AptNum="+aptNum));
		}

		///<summary>Clock events and time adjustments have a clinic too; the check left them out.</summary>
		[TestMethod]
		public void ClinicNumNegative_LooksAtTimeCardsToo() {
			DatabaseMaintenances.TablesWithClinicNumNegative(false,DbmMode.Fix);
			long clockEventNum=ClockEventCrud.Insert(new ClockEvent { EmployeeNum=1,Note="",ClinicNum=-1 });
			long timeAdjustNum=TimeAdjustCrud.Insert(new TimeAdjust { EmployeeNum=1,TimeEntry=DateTime.Now,Note="",ClinicNum=-1 });
			string log=DatabaseMaintenances.TablesWithClinicNumNegative(false,DbmMode.Check);
			StringAssert.Contains(log,"clockevent: 1");
			StringAssert.Contains(log,"timeadjust: 1");
			DatabaseMaintenances.TablesWithClinicNumNegative(false,DbmMode.Fix);
			Assert.AreEqual("0 0",Scalar("SELECT ClinicNum FROM clockevent WHERE ClockEventNum="+clockEventNum)+" "+Scalar("SELECT ClinicNum FROM timeadjust WHERE TimeAdjustNum="+timeAdjustNum));
		}

		[TestMethod]
		public void TheToolsOverNotes_LeaveTheRoutedColumns_AndDoTheRest() {
			Patient patient=BDbmDb.CreatePatient("WideNotes");
			long commlogNum=CommlogT.CreateCommlog(patient.PatNum,text:"x").CommlogNum;
			void Set(string text) {
				BDbmDb.SetText("commlog","Note","CommlogNum",commlogNum,text);
				BDbmDb.SetText("patient","AddrNote","PatNum",patient.PatNum,text);
			}
			void AssertTexts(string commlogNote,string addrNote) {
				Assert.AreEqual(commlogNote,BDbmDb.GetText("commlog","Note","CommlogNum",commlogNum));
				Assert.AreEqual(addrNote,BDbmDb.GetText("patient","AddrNote","PatNum",patient.PatNum));
			}
			DatabaseMaintenances.NotesWithTooMuchWhiteSpace(true,DbmMode.Fix);
			Route(ApiArea.TasksCommlog,ApiArea.SetupLists);
			List<string> listCleaned=new List<string>();
			WideMaintenance.FuncCleanOverride=(apiOperation,listColumns) => {
				listCleaned.Add(apiOperation.OperationId+" "+string.Join(",",listColumns));
				if(apiOperation==ApiOperations.CleanNotesWhiteSpace) {
					return new WhiteSpaceResult { NumberFound=5,Columns=new List<WhiteSpaceResultColumnsItem> { new WhiteSpaceResultColumnsItem { Column="commlog.Note",RowsSigned=2,RowsChanged=1 } } };
				}
				return new InvalidCharactersResult { Columns=listColumns.Select(x => new InvalidCharactersResultColumnsItem { Column=x,CountChars=4,CountRowsFixed=3 }).ToList() };
			};
			string tabs="a"+new string('\t',40)+"b";
			Set(tabs);
			string log=DatabaseMaintenances.NotesWithTooMuchWhiteSpace(true,DbmMode.Fix);
			AssertTexts(tabs,"ab");
			StringAssert.Contains(log,"Notes with too much white space fixed: 6\r\n","the API's and the program's");
			StringAssert.Contains(log,"commlog.Note: 2 signed, left as they are.\r\ncommlog.Note: 1 changed by someone meanwhile, left as they are. Run the tool again.\r\n");
			Set("a\0b");
			DatabaseMaintenances.FixSpecialCharacters();
			AssertTexts("a\0b","ab");
			CollectionAssert.AreEqual(new[] { "TasksCommlog SpecialCharactersInNotes" },_listCalls);
			Set("a\u0001b");
			long countLogs=long.Parse(Scalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.Setup));
			List<DbmInvalidCharResult> listResults=DatabaseMaintenances.InvalidCharsGdiFix(new List<string> { "patient.AddrNote","commlog.Note" });
			AssertTexts("a\u0001b","ab");
			Assert.AreEqual("patient.AddrNote 1, commlog.Note 3",string.Join(", ",listResults.Select(x => x.Label+" "+x.CountRowsFixed)));
			Assert.AreEqual(countLogs+1,long.Parse(Scalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.Setup)),"the API enters its own");
			DatabaseMaintenances.InvalidCharsGdiFix(new List<string> { "commlog.Note" });
			Assert.AreEqual(countLogs+1,long.Parse(Scalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.Setup)));
			CollectionAssert.AreEqual(new[] { "cleanNotesWhiteSpace commlog.Note","cleanInvalidCharacters definition.ItemName","cleanInvalidCharacters commlog.Note",
				"cleanInvalidCharacters commlog.Note" },listCleaned);
			BDbmDb.SetText("commlog","Note","CommlogNum",commlogNum,"x");
		}
	}
}
