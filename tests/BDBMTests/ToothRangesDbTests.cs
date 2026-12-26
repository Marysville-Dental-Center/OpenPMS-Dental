// Database Maintenance, ProcedurelogFixInvalidToothranges: it changes a stored tooth range only where the text has one reading, leaves every other entry as it is, and counts and lists the
// ranges that staff have to look at. Synthetic data only (a made-up Z code).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BDBMTests {
	[TestClass]
	public class ToothRangesDbTests {
		private const string CODE="Z7332";
		private const string LOOK="Procedures with a ToothRange that has to be looked at: ";
		private const string MANUAL="\r\n   Manual fix needed.  Double click to see a break down.\r\n";

		[TestInitialize]
		public void TestInitialize() {
			BDbmDb.Begin();
			ProcedureCodeT.CreateProcCode(CODE,treatmentArea:TreatmentArea.ToothRange);
			Cache.Refresh(InvalidType.ProcCodes);
		}

		private static Procedure NewProcedure(Patient patient,string toothRange,ProcStat procStat=ProcStat.TP) {
			return ProcedureT.CreateProcedure(patient,CODE,procStat,"",50,new DateTime(2026,3,4),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv),toothRange:toothRange);
		}

		private static string Run(Patient patient,DbmMode dbmMode,bool verbose=false) {
			return DatabaseMaintenances.ProcedurelogFixInvalidToothranges(verbose,dbmMode,patient.PatNum);
		}

		private static string Stored(Procedure procedure) {
			return BDbmDb.GetText("procedurelog","ToothRange","ProcNum",procedure.ProcNum);
		}

		///<summary>What each stored text becomes, and whether staff have to look at it afterwards.</summary>
		[TestMethod]
		public void Fix_ChangesOnlyWhatHasOneReading() {
			(string stored,string repaired,bool isToLookAt)[] arrayRanges=new[] {
				("332","3,32",false),("1718","17,18",false),("1132","11,32",false),("120","1,20",false),("1,332,5","1,3,32,5",false),
				("112","112",true),("123","123",true),("189","189",true),("1532","1532",true),("999","999",true),("332,112","3,32,112",true),
				("1-16,332","1-16,3,32",false),("A-C","A-C",false),("A-C,332","A-C,3,32",false),("1-4","1-4",false),
				("AB","A,B",false),("AS","AS",false),("LA","17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32",false),("ur","1,2,3,4,5,6,7,8",false),("LL","17,18,19,20,21,22,23,24",false),
				("LA,3","LA,3",true),("AB,LR","A,B,LR",true),("XY","XY",true),("33","33",true),("A-5","A-5",true),
				("3,1,C","3,1,C",false),("1, 2","1, 2",false),
			};
			Patient patient=BDbmDb.CreatePatient("Ranges");
			List<Procedure> listProcedures=arrayRanges.Select(x => NewProcedure(patient,x.stored)).ToList();
			string look=LOOK+arrayRanges.Count(x => x.isToLookAt)+MANUAL;
			int countRepaired=arrayRanges.Count(x => x.stored!=x.repaired);
			Assert.AreEqual("Procedures found with invalid ToothRange: "+countRepaired+"\r\n"+look,Run(patient,DbmMode.Check));
			Assert.AreEqual("Procedures fixed with invalid ToothRange: "+countRepaired+"\r\n"+look,Run(patient,DbmMode.Fix));
			for(int i=0;i<arrayRanges.Length;i++) {
				Assert.AreEqual(arrayRanges[i].repaired,Stored(listProcedures[i]),arrayRanges[i].stored);
			}
			Assert.AreEqual(look,Run(patient,DbmMode.Check),"Nothing is changed twice.");
		}

		[TestMethod]
		public void Breakdown_NamesEachProcedureToLookAt_AndChangesNothing() {
			Patient patient=BDbmDb.CreatePatient("RangesList");
			NewProcedure(patient,"332");
			NewProcedure(patient,"112",ProcStat.D);//nobody can open a deleted one
			Procedure procedure=NewProcedure(patient,"1,112");
			Assert.AreEqual(LOOK+"1, including:\r\n   PatNum "+patient.PatNum+", ProcNum "+procedure.ProcNum+", "+new DateTime(2026,3,4).ToShortDateString()+", "+CODE+", ToothRange '1,112'\r\n"
				+"   They need to be fixed manually.\r\n",Run(patient,DbmMode.Breakdown));
			Assert.AreEqual("1,112",Stored(procedure));
			Assert.IsTrue(DatabaseMaintenances.MethodHasBreakDown(typeof(DatabaseMaintenances).GetMethod(nameof(DatabaseMaintenances.ProcedurelogFixInvalidToothranges))!));
		}

		[TestMethod]
		public void NothingWrong_SaysNothing_UnlessVerbose() {
			Patient patient=BDbmDb.CreatePatient("RangesGood");
			NewProcedure(patient,"1,2,3");
			foreach(DbmMode dbmMode in new[] { DbmMode.Check,DbmMode.Fix,DbmMode.Breakdown }) {
				Assert.AreEqual("",Run(patient,dbmMode));
			}
			Assert.AreEqual("Procedures found with invalid ToothRange: 0\r\n"+LOOK+"0\r\n",Run(patient,DbmMode.Check,verbose:true));
		}
	}
}
