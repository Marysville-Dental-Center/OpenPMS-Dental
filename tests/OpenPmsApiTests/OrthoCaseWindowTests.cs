// READS-ORTHO, part 2 (docs/port-notes/READS-ORTHO.md): Edit Ortho Case, read once from a scratch database and once from the stand-in of the API: the same texts, rows and buttons; one question for a stored case and
// none for a new one; a case that is gone; the visits in the order of their days (OB3); and a save without reading the case again. Synthetic data only.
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
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OrthoCaseWindowTests {
		private const string ROW_ETAG="\"case-7\"";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private static OrthoCase _orthoCase=null!;
		private static OrthoSchedule _orthoSchedule=null!;
		private static readonly List<(OrthoProcLink link,Procedure procedure)> _listAttached=new List<(OrthoProcLink,Procedure)>();

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Procedures,isApi) {
			}
		}

		#region The practice
		private static void Attach(OrthoProcType orthoProcType,DateTime date,double fee,int unitQty=1) {
			Procedure procedure=new Procedure { PatNum=_patient.PatNum,CodeNum=ProcedureCodes.GetFirstOrDefault(x => x.ProcCode!="").CodeNum,ProcStatus=ProcStat.C,ProcDate=date,ProcFee=fee,UnitQty=unitQty,
				ProvNum=_patient.PriProv };
			procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
			OrthoProcLink orthoProcLink=new OrthoProcLink { OrthoCaseNum=_orthoCase.OrthoCaseNum,ProcNum=procedure.ProcNum,ProcLinkType=orthoProcType };
			orthoProcLink.OrthoProcLinkNum=Crud.OrthoProcLinkCrud.Insert(orthoProcLink);
			_listAttached.Add((orthoProcLink,procedure));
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsOrthoCase").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			if(ProcedureCodes.GetFirstOrDefault(x => x.ProcCode!="")==null) {
				Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="D8080",Descript="Example",AbbrDesc="Ex",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
				Cache.Refresh(InvalidType.AllLocal);
			}
			_patient=new Patient { LName="Alder",FName="Pat",PatStatus=PatientStatus.Patient,PriProv=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			for(int i=1;i<=2;i++) {//two coverages: the secondary portion is shown
				Crud.PatPlanCrud.Insert(new PatPlan { PatNum=_patient.PatNum,InsSubNum=i,Ordinal=(byte)i });
			}
			_orthoCase=new OrthoCase { PatNum=_patient.PatNum,Fee=5000,FeeInsPrimary=1500,FeeInsSecondary=500,FeePat=3000,BandingDate=DateTime.Today.AddMonths(-6),DebondDateExpected=DateTime.Today.AddMonths(18),IsActive=true };
			_orthoCase.OrthoCaseNum=Crud.OrthoCaseCrud.Insert(_orthoCase);
			_orthoSchedule=new OrthoSchedule { BandingAmount=1250,DebondAmount=1250,VisitAmount=400,IsActive=true };
			_orthoSchedule.OrthoScheduleNum=Crud.OrthoScheduleCrud.Insert(_orthoSchedule);
			Crud.OrthoPlanLinkCrud.Insert(new OrthoPlanLink { OrthoCaseNum=_orthoCase.OrthoCaseNum,LinkType=OrthoPlanLinkType.OrthoSchedule,FKey=_orthoSchedule.OrthoScheduleNum,IsActive=true });
			_listAttached.Clear();
			Attach(OrthoProcType.Banding,DateTime.Today.AddMonths(-6),1250);
			Attach(OrthoProcType.Visit,DateTime.Today.AddMonths(-1),400);//entered before the earlier ones
			Attach(OrthoProcType.Visit,DateTime.Today.AddMonths(-5),400);
			Attach(OrthoProcType.Visit,DateTime.Today.AddMonths(-3),200,unitQty:2);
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

		private static string PathEdit => "/api/v1/orthocases/"+_orthoCase.OrthoCaseNum+"/Edit";

		private static DateOnly? ToDate(DateTime date) => date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);

		private static JsonObject MakeEdit(long? payPlanNum=null) {
			return ScreenPractice.ToNode(new OrthoCaseEditWindow { PatNum=_patient.PatNum,RowETag=ROW_ETAG,HasSecondaryInsurance=true,PayPlanNum=payPlanNum,Covers=new Covers { PatNums=new List<long> { _patient.PatNum } },
				OrthoCase=new ApiOrthoCase { OrthoCaseNum=_orthoCase.OrthoCaseNum,PatNum=_patient.PatNum,Fee=(decimal)_orthoCase.Fee,FeeInsPrimary=(decimal)_orthoCase.FeeInsPrimary,
					FeeInsSecondary=(decimal)_orthoCase.FeeInsSecondary,FeePat=(decimal)_orthoCase.FeePat,BandingDate=ToDate(_orthoCase.BandingDate),DebondDateExpected=ToDate(_orthoCase.DebondDateExpected),
					IsTransfer=false,IsActive=true },
				Schedule=new ApiOrthoSchedule { OrthoScheduleNum=_orthoSchedule.OrthoScheduleNum,BandingAmount=(decimal)_orthoSchedule.BandingAmount,DebondAmount=(decimal)_orthoSchedule.DebondAmount,
					VisitAmount=(decimal)_orthoSchedule.VisitAmount,IsActive=true },
				Procedures=_listAttached.Select(x => new OrthoCaseEditWindowProceduresItem { OrthoProcLinkNum=x.link.OrthoProcLinkNum,ProcLinkType=x.link.ProcLinkType.ToString(),ProcNum=x.procedure.ProcNum,
					CodeNum=x.procedure.CodeNum,ProcDate=ToDate(x.procedure.ProcDate),ProcStatus=x.procedure.ProcStatus.ToString(),Fee=(decimal)x.procedure.ProcFee*x.procedure.UnitQty }).ToList() });
		}

		///<summary>Every text, check box and button of the window, and the rows of the schedule.</summary>
		private static List<string> Describe(Form form) {
			List<string> listLines=new List<string>();
			void Add(Control control) {
				if(control is GridOD grid) {
					listLines.AddRange(GetRows(grid).Select(x => "row "+x));
					return;
				}
				listLines.Add(control.Name+"="+control.Text+(control is System.Windows.Forms.CheckBox checkBox ? " "+checkBox.Checked : "")+(control.Enabled ? "" : " disabled"));
				foreach(Control controlChild in control.Controls.Cast<Control>().OrderBy(x => x.Name,StringComparer.Ordinal)) {
					Add(controlChild);
				}
			}
			Add(form);
			return listLines;
		}

		[TestMethod]
		public void AStoredCase_IsTheSame_WithOneQuestion() {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				if(i==1) {
					rig.Practice.DictLists[PathEdit]=x => MakeEdit();
				}
				List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => arrayLines[i]=Describe(form));
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
				if(i==1) {
					Assert.AreEqual("/orthocases/"+_orthoCase.OrthoCaseNum+"/Edit",rig.TakeAsked());
				}
			}
			CollectionAssert.AreEqual(arrayLines[0],arrayLines[1],"Database:\n"+string.Join("\n",arrayLines[0].Except(arrayLines[1]))+"\nAPI:\n"+string.Join("\n",arrayLines[1].Except(arrayLines[0])));
			Assert.IsTrue(arrayLines[1].Any(x => x.StartsWith("textTotalCompleted=2450.00")),"The banding, and three visits of 400, one of them two units.");
		}

		///<summary>OB3: they stood as the database gave them.</summary>
		[TestMethod]
		public void TheVisits_AreInTheOrderOfTheirDays() {
			string expected=string.Join(",",new[] { -5,-3,-1 }.Select(x => DateTime.Today.AddMonths(x).ToShortDateString()));
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				if(isApi) {
					rig.Practice.DictLists[PathEdit]=x => MakeEdit();
				}
				InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form =>
					Assert.AreEqual(expected,string.Join(",",GetRows(WindowRig.Get<GridOD>(form,"gridOrthoSchedule")).Where(x => x.StartsWith("Visit|")).Select(x => x.Split('|')[3]).Take(3)),"Through the API: "+isApi));
			}
		}

		[TestMethod]
		public void ANewCase_AsksNothing() {
			using Rig rig=new Rig(isApi:true);
			foreach(bool hasSecondary in new[] { true,false }) {
				InWindow(() => new FormOrthoCase(true,_patient) { HasSecondaryInsuranceNew=hasSecondary },"FormOrthoCase_Load",form =>
					Assert.AreEqual(hasSecondary,WindowRig.Get<bool>(form,"_isShowingSecondary")));
				Assert.AreEqual("",rig.TakeAsked());
			}
		}

		[TestMethod]
		public void ACaseThatIsGone_IsSaid_AndTheWindowCloses() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,new OrthoCase { OrthoCaseNum=987654,PatNum=_patient.PatNum }),"FormOrthoCase_Load",form =>
				Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],"This ortho case was deleted.");
		}

		///<summary>The save has the ETag that came with the window, so nothing is read before it.</summary>
		[TestMethod]
		public void ASave_ReadsNothingBefore() {
			using Rig rig=new Rig(isApi:true);
			OrthoCaseEditData orthoCaseEditData=OrthoCaseReads.Read(MakeEdit(payPlanNum:41));
			Assert.AreEqual(41,orthoCaseEditData.PayPlanNum);
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => MakeEdit()["OrthoCase"]!.DeepClone(),call => null!);//its If-Match is looked at here
			OrthoCasesApi.Save(orthoCaseEditData.OrthoCase.Copy(),orthoCaseEditData.OrthoCase,new OrthoCaseSave { BandingAmount=1250,DebondAmount=1250,AllVisitsAmount=2500,VisitAmount=400,
				BandingProcNum=_listAttached[0].procedure.ProcNum },orthoCaseEditData.RowETag);
			Assert.AreEqual(ROW_ETAG,rig.Kit.Server.GetRequests().Single().DictHeaders["If-Match"]);
			Assert.AreEqual("POST /orthocases/Save",rig.TakeAsked());
		}

		[TestMethod]
		public void AnAnswerThatCannotBeUsed_IsRefused() {
			foreach(Action<JsonObject> action in new Action<JsonObject>[] { x => x["RowETag"]="",x => x.Remove("OrthoCase"),x => x["Procedures"]![0]!["ProcStatus"]="Unknown" }) {
				JsonObject jsonObject=MakeEdit();
				action(jsonObject);
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => OrthoCaseReads.Read(jsonObject)).Code);
			}
		}
	}
}
