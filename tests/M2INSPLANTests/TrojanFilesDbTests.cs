// BUGS-INSURANCE-3 (docs/specs/api-insurance-setup.md, bugs 54 to 58): Trojan's files, read as another program's: a line without a Trojan ID never touches the plans that are not
// Trojan's, and a line that cannot be used stops nothing; no carrier without a plan or without a name. On the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class TrojanFilesDbTests {
		///<summary>An assembly this project does not reference.</summary>
		private static readonly Type _typeTrojan=Type.GetType("OpenPmsDental.Bridges.Trojan, WpfControlsOD",throwOnError:true)!;
		private readonly List<string> _listShown=new List<string>();
		private readonly List<string> _listReported=new List<string>();
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
			_folder=Path.Combine(Path.GetTempPath(),"TrojanFiles_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_folder!="") {
				Directory.Delete(_folder,true);
			}
		}

		#region DELETEDPLANS.TXT
		private static string Line(string trojanID,string status,string contact) {
			return string.Join("\t",new[] { trojanID,status,"",contact,"","","","The group ended" }.Select(x => "\""+x+"\""));
		}

		///<summary>Reads the file as the start-up does; what it reports and shows is kept.</summary>
		private string ProcessDeleted(string text) {
			string file=Path.Combine(_folder,"DELETEDPLANS.TXT");
			File.WriteAllText(file,text);
			ProcessDeletedFile(file);
			return file;
		}

		private void ProcessDeletedFile(string file) {
			Action<DataTable,Collection<string[]>,bool> actionPrint=(table,collectionRecords,isTrojan) => _listReported.AddRange(
				table.Select().Select(x => (isTrojan ? "Trojan " : "Patient ")+x["TrojanID"]));
			Action<string> actionShow=_listShown.Add;
			MethodInfo methodInfo=_typeTrojan.GetMethod("ProcessDeletedPlans",new[] { typeof(string),actionPrint.GetType(),actionShow.GetType() })!;
			methodInfo.Invoke(null,new object[] { file,actionPrint,actionShow });
		}

		private static bool IsCovered(Covered covered) {
			return PatPlans.GetPatPlansForPat(covered.Patient.PatNum).Count==1;
		}

		///<summary>The first line has no ID and is "finally deleted": it was taken for every plan without one, and all their patients lost their insurance when the program started.
		///</summary>
		[TestMethod]
		public void DeletedPlans_ALineWithoutAnID_TouchesNoPlan_AndTheRestIsDone() {
			string trojanID1="T1"+Next();
			string trojanID2="T2"+Next();
			InsPlan planOther=NewPlan();//not Trojan's
			Covered coveredOther=Cover(planOther.PlanNum);
			long aptNumOther=NewAppt(coveredOther.Patient.PatNum,planOther.PlanNum).AptNum;
			Covered covered1=Cover(NewPlan(x => x.TrojanID=trojanID1).PlanNum);
			Covered covered2=Cover(NewPlan(x => x.TrojanID=trojanID2).PlanNum);
			string file=ProcessDeleted(Line("","F","T")+"\r\n"+Line("   ","F","P")+"\r\n"+"\r\n   \r\n"
				+"\"T3\"\t\"F\"\r\n"//ends too early
				+"\"\r\n"
				+Line(trojanID1,"F","T")+"\r\n"
				+trojanID2+"\tF\t\tP");//no quotes, no reason, no end of line
			Assert.IsTrue(IsCovered(coveredOther),"The patient of a plan that is not Trojan's keeps it.");
			Assert.AreEqual(planOther.PlanNum,Appointments.GetOneApt(aptNumOther).InsPlan1);
			Assert.AreEqual("",InsPlans.GetPlan(planOther.PlanNum,new List<InsPlan>()).PlanNote);
			Assert.IsFalse(IsCovered(covered1) || IsCovered(covered2),"The lines after it are done.");
			CollectionAssert.AreEquivalent(new[] { "Trojan "+trojanID1,"Patient "+trojanID2 },_listReported,"The reports name the plans of the file alone.");
			string shown=_listShown.Single();
			StringAssert.EndsWith(shown,"Without a Trojan ID: 3\r\nNot complete: 1");
			Assert.IsFalse(File.Exists(file));
		}

		[TestMethod]
		public void DeletedPlans_AnID_IsNeverSql() {
			string trojanID="T"+Next();
			Covered covered=Cover(NewPlan(x => x.TrojanID=trojanID).PlanNum);
			ProcessDeleted(Line("x' OR '1'='1","P","T")+"\r\n"+Line("it's 5","P","P")+"\r\n"+Line(trojanID,"P","P")+"\r\n");
			CollectionAssert.AreEqual(new[] { "Patient "+trojanID },_listReported);
			Assert.IsTrue(IsCovered(covered),"Pending only.");
			Assert.AreEqual(0,_listShown.Count);
		}

		[TestMethod]
		public void DeletedPlans_TooLarge_IsNotRead_AndStays() {
			string file=Path.Combine(_folder,"DELETEDPLANS.TXT");
			using(FileStream fileStream=File.Create(file)) {
				fileStream.SetLength(TrojanDeletedPlans.BytesMax+1);
			}
			ProcessDeletedFile(file);
			StringAssert.StartsWith(_listShown.Single(),"This file is too large");
			Assert.IsTrue(File.Exists(file));
			File.WriteAllText(file,"");
			ProcessDeletedFile(file);
			Assert.IsTrue(File.Exists(file),"Empty: Trojan can be filling it.");
		}

		[TestMethod]
		public void ABlankID_FindsNoPlan_WhoeverAsks() {
			InsPlan plan=NewPlan();
			Covered covered=Cover(plan.PlanNum);
			foreach(string? trojanID in new[] { "","   ",null,"\t","--" }) {
				Assert.AreEqual(0,InsPlans.GetByTrojanID(trojanID).Length);
				Assert.IsNull(TrojanQueries.GetPlanWithTrojanID(trojanID));
				Collection<string[]> collectionRecords=new Collection<string[]> { new[] { trojanID!,"P","","T","","","","" } };
				Assert.AreEqual(0,TrojanQueries.GetPendingDeletionTable(collectionRecords).Rows.Count);
				Assert.AreEqual(0,TrojanQueries.GetPendingDeletionTableTrojan(collectionRecords).Rows.Count);
				_typeTrojan.GetMethod("DropPlans")!.Invoke(null,new object?[] { trojanID });
			}
			Assert.IsTrue(IsCovered(covered));
			Assert.AreEqual("",InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()).PlanNote);
		}
		#endregion DELETEDPLANS.TXT

		#region ALLPLANS.TXT
		private static int ProcessPlan(string? trojanID,string carrierName) {
			TrojanObject trojanObject=new TrojanObject { TROJANID=trojanID,MAILTO=carrierName,PLANDESC="Trojan group",POLICYNO="T100",ENAME="",BenefitNotes="From Trojan",PlanNote="From Trojan",
				BenefitList=new List<Benefit>() };
			return (int)_typeTrojan.GetMethod("ProcessTrojanPlan")!.Invoke(null,new object[] { trojanObject,false,true })!;
		}

		[TestMethod]
		public void PlanUpdate_WithoutAPlanHere_MakesNoCarrier() {
			string carrierName="Trojan Dental "+Next();
			Assert.AreEqual(0,ProcessPlan("T"+Next(),carrierName));
			Assert.AreEqual(0,Count("carrier WHERE CarrierName='"+POut.String(carrierName)+"'"),"The file has plans of other practices' patients.");
			string trojanID="T"+Next();
			InsPlan plan=NewPlan(x => x.TrojanID=trojanID);
			Assert.AreEqual(1,ProcessPlan(trojanID,carrierName));
			Assert.AreEqual(1,Count("carrier WHERE CarrierName='"+POut.String(carrierName)+"'"));
			Assert.AreEqual("T100",InsPlans.GetPlan(plan.PlanNum,new List<InsPlan>()).GroupNum);
		}

		[TestMethod]
		public void PlanUpdate_WithoutAnID_ChangesNoPlan() {
			NewPlan();
			foreach(string? trojanID in new[] { null,""," " }) {
				Assert.AreEqual(0,ProcessPlan(trojanID,"Trojan Dental "+Next()));
			}
			Assert.AreEqual(0,Count("insplan WHERE GroupName='Trojan group' AND TrojanID=''"));
		}
		#endregion ALLPLANS.TXT

		///<summary>The query for administrators in the port note finds the plans that were marked as dropped though they had no Trojan ID, and not those Trojan did drop.</summary>
		[TestMethod]
		public void TheNotesQuery_FindsThePlansDroppedWithoutAnID() {
			string trojanID="T"+Next();
			InsPlan planTrojan=NewPlan(x => x.TrojanID=trojanID);
			_typeTrojan.GetMethod("DropPlans")!.Invoke(null,new object[] { trojanID });
			InsPlan plan=NewPlan();
			InsPlan planOld=plan.Copy();
			plan.PlanNote="PLAN DROPPED BY TROJAN\r\n"+new string('x',300);//as DropPlans("") did
			InsPlans.Update(plan,planOld);
			string note=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("docs","port-notes","BUGS-INSURANCE-3.md"))).Replace("\r\n","\n");
			string query=note.Split("```sql\n")[1].Split("```")[0];
			List<long> listPlanNums=DataCore.GetTable(query).Select().Select(x => PIn.Long(x["PlanNum"].ToString())).ToList();
			CollectionAssert.Contains(listPlanNums,plan.PlanNum);
			CollectionAssert.DoesNotContain(listPlanNums,planTrojan.PlanNum);
		}

		#region Carriers without a name
		[TestMethod]
		public void CarrierName_OfSpaces_IsNone() {
			Assert.IsTrue(Carriers.IsNameBlank("   ") && Carriers.IsNameBlank("") && Carriers.IsNameBlank(null));
			Assert.IsFalse(Carriers.IsNameBlank(" Example Dental"));
			foreach((string form,string control) in new[] { ("FormCarrierEdit.cs","textCarrierName"),("FormInsPlan.cs","textCarrier") }) {
				string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms",form)));
				StringAssert.Contains(source,"if(Carriers.IsNameBlank("+control+".Text))");
			}
		}
		#endregion Carriers without a name
	}
}
