// Postcards: how many go on a sheet is a stored number. One that the setup can't save, as an old or damaged database can have it, must not print pages without end. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class PostcardsPerSheetDbTests {
		private string _perSheetBefore="";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_perSheetBefore=PrefC.GetString(PrefName.RecallPostcardsPerSheet);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_perSheetBefore!="") {
				Prefs.UpdateString(PrefName.RecallPostcardsPerSheet,_perSheetBefore);
			}
		}

		[TestMethod]
		[DataRow("0",3)]
		[DataRow("-1",3)]
		[DataRow("2",3)]
		[DataRow("1",1)]
		[DataRow("3",3)]
		[DataRow("4",4)]
		public void ANumberThatTheSetupCannotSave_CountsAsThree(string stored,int perSheet) {
			Prefs.UpdateString(PrefName.RecallPostcardsPerSheet,stored);
			Assert.AreEqual((long)perSheet,PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet));
		}

		///<summary>Seven cards of the Birthdays report. The pages are counted, so that one without end fails here and does not hold up the run.</summary>
		[TestMethod]
		[DataRow("0",3)]
		[DataRow("3",3)]
		[DataRow("4",2)]
		public void TheCards_ComeToAnEnd(string stored,int pagesExpected) {
			Prefs.UpdateString(PrefName.RecallPostcardsPerSheet,stored);
			int pages=0;
			WindowRig.Run(() => {
				using FormRpBirthday formRpBirthday=new FormRpBirthday();
				using DataTable table=new DataTable();
				foreach(string column in new[] { "LName","FName","Preferred","Address","Address2","City","State","Zip","Birthdate","Age" }) {
					table.Columns.Add(column);
				}
				for(int i=0;i<7;i++) {
					table.Rows.Add("Sample","Jane","","1 Example St","","Exampletown","CA","90000","01/05/1980","46");
				}
				WindowRig.Set(formRpBirthday,"BirthdayTable",table);
				using Bitmap bitmap=new Bitmap(1100,1100);
				using Graphics g=Graphics.FromImage(bitmap);
				Rectangle rectangle=stored=="4" ? new Rectangle(0,0,1100,850) : new Rectangle(0,0,850,1100);
				PrintPageEventArgs printPageEventArgs=new PrintPageEventArgs(g,rectangle,rectangle,new PageSettings());
				do {
					printPageEventArgs.HasMorePages=false;
					typeof(FormRpBirthday).GetMethod("pdCards_PrintPage",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formRpBirthday,new object[] { formRpBirthday,printPageEventArgs });
					pages++;
				}
				while(printPageEventArgs.HasMorePages && pages<20);
			});
			Assert.AreEqual(pagesExpected,pages);
		}
	}
}
