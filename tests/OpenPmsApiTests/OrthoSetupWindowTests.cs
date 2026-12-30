// READS-ORTHO, part 4 (docs/port-notes/READS-ORTHO.md): the orthodontic setup of a coverage and the columns of the Ortho Chart, through the stand-in of the API and from the database: what is asked, and only when it
// is needed; and that nothing is done when nobody knows the answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OrthoSetupWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patientBanded=null!;
		private static Patient _patientNew=null!;

		private sealed class Rig:ListWindowRig {
			public Rig(ApiArea apiArea,bool isApi):base(_dbName,apiArea,isApi) {
			}
		}

		#region The practice
		private static Patient AddPatient(string lName) {
			Patient patient=new Patient { LName=lName,FName="Pat",PatStatus=PatientStatus.Patient,PriProv=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsOrthoSetup").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			long codeNum=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="D8080.t",Descript="Example",AbbrDesc="Ex",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			DataCore.NonQ("UPDATE preference SET ValueString='"+POut.Long(codeNum)+"' WHERE PrefName='OrthoPlacementProcsList'");
			Cache.Refresh(InvalidType.AllLocal);
			CollectionAssert.Contains(ProcedureCodes.GetOrthoBandingCodeNums(),codeNum);
			_patientBanded=AddPatient("Alder");
			_patientNew=AddPatient("Birch");
			Crud.ProcedureCrud.Insert(new Procedure { PatNum=_patientBanded.PatNum,CodeNum=codeNum,ProcStatus=ProcStat.C,ProcDate=DateTime.Today.AddMonths(-2),ProvNum=_patientBanded.PriProv,UnitQty=1 });
			Crud.ProcedureCrud.Insert(new Procedure { PatNum=_patientNew.PatNum,CodeNum=codeNum,ProcStatus=ProcStat.TP,ProcDate=DateTime.Today,ProvNum=_patientNew.PriProv,UnitQty=1 });
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		private static JsonObject MakeProcedures(Dictionary<string,string> dictQuery) {
			return ListsPractice.MakePage(dictQuery,Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE PatNum="+POut.Long(long.Parse(dictQuery["PatNum"])))
				.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),x)).ToList());
		}

		///<summary>A day for the next claim needs a completed banding, both ways to read; without a day nothing is asked.</summary>
		[TestMethod]
		public void ANextClaim_NeedsACompletedBanding() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(ApiArea.InsuranceSetup,isApi);
				if(isApi) {
					rig.Practice.DictLists["/api/v1/procedurelogs"]=MakeProcedures;
				}
				foreach((Patient patient,string date,bool isSaved) in new[] { (_patientBanded,"1/1/2027",true),(_patientNew,"1/1/2027",false),(_patientNew,"",true) }) {
					PatPlan patPlan=new PatPlan { PatNum=patient.PatNum,OrthoAutoFeeBilledOverride=-1 };
					List<string> listMessages=WindowRig.Run(() => {
						using FormOrthoPat form=new FormOrthoPat(patPlan,new InsPlan(),"Sample Dental","S-1",100,patient) { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-20000,-20000),ShowInTaskbar=false };
						form.Show();//the day is stored only while its box is shown
						Assert.AreEqual(patient.LName+", Pat",WindowRig.Get<Control>(form,"textPatient").Text);
						WindowRig.Get<Control>(form,"textDateNextClaim").Text=date;
						WindowRig.Call(form,"butSave_Click");
						Assert.AreEqual(isSaved ? DialogResult.OK : DialogResult.None,form.DialogResult,patient.LName+" "+date+", through the API: "+isApi);
					});
					Assert.AreEqual(isSaved ? 0 : 1,listMessages.Count,string.Join(" | ",listMessages));
					Assert.AreEqual(isSaved && date!="" ? new DateTime(2027,1,1) : DateTime.MinValue,patPlan.OrthoAutoNextClaimDate);
					if(isApi) {
						Assert.AreEqual(date=="" ? 0 : 1,rig.TakeAsked().Split('\n',StringSplitOptions.RemoveEmptyEntries).Length);
					}
				}
			}
		}

		[TestMethod]
		public void WithoutAnAnswer_TheNextClaimIsNotSaved() {
			using Rig rig=new Rig(ApiArea.InsuranceSetup,isApi:true);
			rig.Practice.DictLists["/api/v1/procedurelogs"]=MakeProcedures;
			rig.Practice.IsDown=true;
			PatPlan patPlan=new PatPlan { PatNum=_patientBanded.PatNum,OrthoAutoFeeBilledOverride=-1 };
			List<string> listMessages=WindowRig.Run(() => {
				using FormOrthoPat form=new FormOrthoPat(patPlan,new InsPlan(),"Sample Dental","S-1",100,_patientBanded);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Get<Control>(form,"textDateNextClaim").Text="1/1/2027";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(DateTime.MinValue,patPlan.OrthoAutoNextClaimDate);
		}

		[TestMethod]
		public void AColumnInUse_IsKnownWithOneQuestion_AndAnAnswerWithoutTheCountIsRefused() {
			using Rig rig=new Rig(ApiArea.Clinical,isApi:true);
			int count=3;
			rig.Practice.DictLists["/api/v1/patients/RecordUses"]=x => new JsonObject { ["Uses"]=count<0 ? new JsonArray()
				: new JsonArray(new JsonObject { ["Use"]="Entries",["Count"]=x["FieldName"]=="Upper wire" ? count : 0,["HasMore"]=false,["Items"]=new JsonArray() }) };
			Assert.IsTrue(OrthoChartReads.IsFieldInUse("Upper wire"));
			Assert.AreEqual("/patients/RecordUses?Kind=OrthoChartField&FieldName=Upper wire",rig.TakeAsked());
			Assert.IsFalse(OrthoChartReads.IsFieldInUse("Lower wire"));
			count=-1;
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => OrthoChartReads.IsFieldInUse("Upper wire")).Code);
		}
	}
}
