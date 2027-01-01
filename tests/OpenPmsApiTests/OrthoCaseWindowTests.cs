// READS-ORTHO, part 2 (docs/port-notes/READS-ORTHO.md): Edit Ortho Case, read once from a scratch database and once from the stand-in of the API: the same texts, rows and buttons; one question for a stored case and
// none for a new one; a case that is gone; the visits in the order of their days (OB3); and a save beside somebody else's change. Synthetic data only.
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

		private static JsonObject MakeEditStored(decimal visitAmount,bool isActive,DateTime dateDebond) {
			JsonObject jsonObject=MakeEditPlanned(visitAmount);
			jsonObject["OrthoCase"]!["IsActive"]=isActive;
			jsonObject["OrthoCase"]!["DebondDateExpected"]=dateDebond.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
			return jsonObject;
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

		///<summary>The treatment has not started, so everything can be typed.</summary>
		private static JsonObject MakeEditPlanned(decimal visitAmount) {
			JsonObject jsonObject=MakeEdit();
			JsonArray jsonArrayProcedures=jsonObject["Procedures"]!.AsArray();
			while(jsonArrayProcedures.Count>1) {
				jsonArrayProcedures.RemoveAt(1);
			}
			jsonArrayProcedures[0]!["ProcStatus"]=ProcStat.TP.ToString();
			jsonObject["Schedule"]!["VisitAmount"]=visitAmount;
			return jsonObject;
		}

		///<summary>saveOrthoCase takes the whole schedule, and the version of the case does not change with it: a save of the date alone put the amount per visit back.</summary>
		[TestMethod]
		public void AColleaguesAmountPerVisit_Stays_WhenOnlyTheDateIsTypedHere() {
			using Rig rig=new Rig(isApi:true);
			decimal visitAmount=400;
			JsonObject? body=null;
			rig.Practice.DictLists[PathEdit]=x => MakeEditPlanned(visitAmount);
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				body=call.Body;
				return MakeEdit()["OrthoCase"]!.DeepClone();
			},call => null!);
			DateTime dateDebond=DateTime.Today.AddMonths(20);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				visitAmount=250;
				WindowRig.Get<Control>(form,"textExpectedDebondDate").Text=dateDebond.ToShortDateString();
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(250m,(decimal)body!["VisitAmount"]!);
			Assert.AreEqual(2500m,(decimal)body["AllVisitsAmount"]!);
			Assert.AreEqual(dateDebond.ToString("yyyy-MM-dd"),(string?)body["DebondDateExpected"]);
		}

		///<summary>The first save is stored and its answer lost: the second try is no change of somebody else, also with more typed since. What somebody else changes after it is theirs, although the window never read what
		///its own save had left.</summary>
		[TestMethod]
		[DataRow("nothing","500.00","")]
		[DataRow("nothing","250.00","")]
		[DataRow("nothing","400.00","")]
		[DataRow("the date","250.00","")]
		[DataRow("the amount","250.00","(amount per visit)")]
		[DataRow("closed","250.00","(closed)")]
		public void ASaveWithoutAnAnswer_IsFinishedFirst(string changed,string textNext,string refusal) {
			using Rig rig=new Rig(isApi:true);
			decimal visitAmount=400;
			bool isActive=true;
			DateTime dateDebond=_orthoCase.DebondDateExpected;
			List<decimal> listSent=new List<decimal>();
			rig.Practice.DictLists[PathEdit]=x => MakeEditStored(visitAmount,isActive,dateDebond);
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				visitAmount=(decimal)call.Body["VisitAmount"]!;
				listSent.Add(visitAmount);
				return MakeEditStored(visitAmount,isActive,dateDebond)["OrthoCase"]!.DeepClone();
			},call => null!);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				Control textVisitAmount=WindowRig.Get<Control>(form,"textVisitAmount");
				textVisitAmount.Text="500.00";
				rig.Kit.Api.CountAnswersToLose=1000;//and of the retries
				WindowRig.Call(form,"ButSave_Click");
				rig.Kit.Api.CountAnswersToLose=0;
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				Assert.AreEqual(500m,visitAmount,"It is stored.");
				dateDebond=changed=="the date" ? dateDebond.AddMonths(1) : dateDebond;
				visitAmount=changed=="the amount" ? 350 : visitAmount;
				isActive=changed!="closed";
				textVisitAmount.Text=textNext;
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(refusal=="" ? DialogResult.OK : DialogResult.None,form.DialogResult);
			});
			Assert.AreEqual(refusal=="" ? 1 : 2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages.Last(),refusal);
			Assert.AreEqual(changed=="the amount" ? 350m : refusal!="" ? 500m : decimal.Parse(textNext,System.Globalization.CultureInfo.InvariantCulture),visitAmount);
			Assert.AreEqual(refusal!="" || textNext=="500.00" ? 1 : 2,listSent.Count,"Each is done once: "+string.Join(", ",listSent));
		}

		///<summary>A new case is stored and the answer lost: the second try is the same save, with its key. It went with another key and was refused, as the patient had an active case by then: the window's own.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ANewCaseWithoutAnAnswer_IsNotTakenForASecondOne(bool isChangedSince) {
			using Rig rig=new Rig(isApi:true);
			int countStored=0;
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				if(countStored>0) {
					throw new FakeSetupListsApi.Refusal(409,"active_case","The patient has an active ortho case already.");
				}
				countStored++;
				return MakeEdit()["OrthoCase"]!.DeepClone();
			},call => "");//a new one has no If-Match
			List<string> listMessages=InWindow(() => new FormOrthoCase(true,_patient) { HasSecondaryInsuranceNew=true },"FormOrthoCase_Load",form => {
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkIsTransfer").Checked=true;//without a banding procedure
				foreach((string name,string text) in new[] { ("textTotalFee","5000.00"),("textPrimaryInsuranceFee","1500.00"),("textSecondaryInsuranceFee","500.00"),("textPatientFee","3000.00"),
					("textBandingAmount","0.00"),("textBandingPercent","0"),("textDebondAmount","1000.00"),("textDebondPercent","20"),("textAllVisitsAmount","4000.00"),("textAllVisitsPercent","80"),
					("textVisitAmount","400.00"),("textVisitPercent","8"),("textVisitCountPlanned","10"),("textBandingDate",DateTime.Today.ToShortDateString()),
					("textExpectedDebondDate",DateTime.Today.AddMonths(18).ToShortDateString()) })
				{
					WindowRig.Get<Control>(form,name).Text=text;
				}
				rig.Kit.Api.CountAnswersToLose=1000;//and of the retries
				WindowRig.Call(form,"ButSave_Click");
				rig.Kit.Api.CountAnswersToLose=0;
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				Assert.AreEqual(1,countStored);
				if(isChangedSince) {
					WindowRig.Get<Control>(form,"textExpectedDebondDate").Text=DateTime.Today.AddMonths(20).ToShortDateString();
				}
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(isChangedSince ? DialogResult.None : DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual(1,countStored);
			Assert.AreEqual(isChangedSince ? 2 : 1,listMessages.Count,string.Join(" | ",listMessages));
			if(isChangedSince) {
				StringAssert.Contains(listMessages.Last(),"This was saved before");
			}
		}

		///<summary>The first save never reached the case, and somebody else changed only the schedule meanwhile, which leaves the version of the row as it is: sent once more word for word, it would put their amounts
		///back.</summary>
		[TestMethod]
		public void ASaveThatWasNotDone_DoesNotPutBackWhatSomebodyElseChangedSince() {
			using Rig rig=new Rig(isApi:true);
			decimal visitAmount=400;
			bool isAway=true;
			JsonObject? body=null;
			rig.Practice.DictLists[PathEdit]=x => MakeEditStored(visitAmount,isActive:true,_orthoCase.DebondDateExpected);
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				if(isAway) {
					throw new FakeSetupListsApi.Refusal(503,"unavailable","Not now.");
				}
				body=call.Body;
				return MakeEditStored(visitAmount,true,_orthoCase.DebondDateExpected)["OrthoCase"]!.DeepClone();
			},call => null!);
			DateTime dateDebond=_orthoCase.DebondDateExpected.AddMonths(2);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				WindowRig.Get<Control>(form,"textExpectedDebondDate").Text=dateDebond.ToShortDateString();
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				isAway=false;
				visitAmount=250;
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(250m,(decimal)body!["VisitAmount"]!,"the other's");
			Assert.AreEqual(dateDebond.ToString("yyyy-MM-dd"),(string?)body["DebondDateExpected"]);
		}

		///<summary>Somebody else changed the amount before the first save, which sent it as theirs, for only the date was typed. The box still shows the old amount: another one typed into it after the lost answer does not
		///write over theirs. isChangedAgain: the case was changed once more after the first save, so that one does not go again.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void WhatTheFirstSaveSentForSomebodyElse_StaysTheirs(bool isChangedAgain) {
			using Rig rig=new Rig(isApi:true);
			decimal visitAmount=400;
			decimal feePat=3000;
			DateTime dateDebond=_orthoCase.DebondDateExpected;
			JsonObject MakeStored() {
				JsonObject jsonObject=MakeEditStored(visitAmount,true,dateDebond);
				jsonObject["OrthoCase"]!["FeePat"]=feePat;
				jsonObject["OrthoCase"]!["FeeInsPrimary"]=4500-feePat;
				return jsonObject;
			}
			rig.Practice.DictLists[PathEdit]=x => MakeStored();
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				visitAmount=(decimal)call.Body["VisitAmount"]!;
				dateDebond=DateTime.Parse((string)call.Body["DebondDateExpected"]!,System.Globalization.CultureInfo.InvariantCulture);
				return MakeStored()["OrthoCase"]!.DeepClone();
			},call => null!);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				visitAmount=350;
				WindowRig.Get<Control>(form,"textExpectedDebondDate").Text=dateDebond.AddMonths(2).ToShortDateString();
				rig.Kit.Api.CountAnswersToLose=1000;
				WindowRig.Call(form,"ButSave_Click");
				rig.Kit.Api.CountAnswersToLose=0;
				Assert.AreEqual(350m,visitAmount);
				feePat=isChangedAgain ? 2500 : feePat;
				WindowRig.Get<Control>(form,"textVisitAmount").Text="250.00";
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[1],"(amount per visit)");
			Assert.AreEqual(350m,visitAmount);
		}

		///<summary>Close is done and its answer lost, and the user goes on and saves: they read that it was their own Close, and not another computer.</summary>
		[TestMethod]
		public void ACloseWithoutAnAnswer_ThenSave_IsToldAsOnesOwn() {
			using Rig rig=new Rig(isApi:true);
			bool isActive=true;
			rig.Practice.DictLists[PathEdit]=x => MakeEditStored(400,isActive,_orthoCase.DebondDateExpected);
			rig.Kit!.Api.Serve(ApiOperations.SaveOrthoCase,call => {
				isActive&=(bool?)call.Body["IsClosed"]!=true;
				return MakeEditStored(400,isActive,_orthoCase.DebondDateExpected)["OrthoCase"]!.DeepClone();
			},call => null!);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				rig.Kit.Api.CountAnswersToLose=1000;
				WindowRig.Call(form,"ButCloseOrthoCase_Click");
				rig.Kit.Api.CountAnswersToLose=0;
				Assert.IsFalse(isActive);
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[1],"was closed by your last try");
		}

		///<summary>With one insurance the patient's portion is worked out. 15o0 counted as 0: the patient got the whole fee, the box showed 0.00 as soon as it was left, and Save took it.</summary>
		[TestMethod]
		public void AMistypedInsurancePortion_IsNotZero_AndThePatientDoesNotGetTheWholeFee() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathEdit]=x => {
				JsonObject jsonObject=MakeEditPlanned(400);
				jsonObject["HasSecondaryInsurance"]=false;
				jsonObject["OrthoCase"]!["FeeInsSecondary"]=0;
				jsonObject["OrthoCase"]!["FeePat"]=3500;
				return jsonObject;
			};
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				Control textPrimaryInsuranceFee=WindowRig.Get<Control>(form,"textPrimaryInsuranceFee");
				textPrimaryInsuranceFee.Text="15o0";
				WindowRig.Call(form,"TextPrimaryInsuranceFee_Leave");
				Assert.AreEqual("15o0",textPrimaryInsuranceFee.Text,"What was typed stays to be corrected.");
				Assert.AreEqual("",WindowRig.Get<Control>(form,"textPatientFee").Text);
				WindowRig.Call(form,"TextPatientFee_Leave");//Tab goes through it
				Assert.AreEqual("15o0|",textPrimaryInsuranceFee.Text+"|"+WindowRig.Get<Control>(form,"textPatientFee").Text);
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				textPrimaryInsuranceFee.Text="1500";
				WindowRig.Call(form,"TextPrimaryInsuranceFee_Leave");
				Assert.AreEqual("1500.00|3500.00",textPrimaryInsuranceFee.Text+"|"+WindowRig.Get<Control>(form,"textPatientFee").Text);
			});
			StringAssert.Contains(listMessages.Single(),"'Primary Insurance'");
			Assert.IsFalse(rig.TakeAsked().Contains("POST"));
		}

		///<summary>A box that was emptied because another one is mistyped, or has too much, is left with Tab: it became 0, the other one was worked out from that, and what was typed there was gone.</summary>
		[TestMethod]
		[DataRow("PatientFee","3ooo","PrimaryInsuranceFee")]
		[DataRow("PrimaryInsuranceFee","6000","PatientFee")]
		[DataRow("BandingPercent","2o","BandingAmount")]
		[DataRow("DebondAmount","9000","DebondPercent")]
		[DataRow("AllVisitsPercent","120","AllVisitsAmount")]
		[DataRow("VisitCountPlanned","six","VisitPercent,VisitAmount")]
		[DataRow("VisitPercent","8,x","VisitAmount,VisitCountPlanned")]
		[DataRow("VisitAmount","4000","VisitPercent,VisitCountPlanned")]
		public void AnEmptiedBox_ThatIsLeft_KeepsWhatWasMistyped(string box,string text,string boxesLeft) {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathEdit]=x => {
				JsonObject jsonObject=MakeEditPlanned(400);
				jsonObject["HasSecondaryInsurance"]=false;
				jsonObject["OrthoCase"]!["FeeInsSecondary"]=0;
				jsonObject["OrthoCase"]!["FeePat"]=3500;
				return jsonObject;
			};
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				WindowRig.Get<Control>(form,"text"+box).Text=text;
				foreach(string boxLeft in boxesLeft.Split(',')) {
					Assert.AreEqual("",WindowRig.Get<Control>(form,"text"+boxLeft).Text,boxLeft);
					WindowRig.Call(form,"Text"+boxLeft+"_Leave");
					Assert.AreEqual("",WindowRig.Get<Control>(form,"text"+boxLeft).Text,boxLeft);
				}
				Assert.AreEqual(text,WindowRig.Get<Control>(form,"text"+box).Text);
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsFalse(rig.TakeAsked().Contains("POST"));
		}

		///<summary>Detach from a visit that is still open: the rows below it are selected with it, and the debond has a procedure. The visit has none, and the button failed.</summary>
		[TestMethod]
		public void Detach_FromAnOpenVisit_AsksFirst() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathEdit]=x => {
				JsonObject jsonObject=MakeEdit();
				JsonArray jsonArrayProcedures=jsonObject["Procedures"]!.AsArray();
				while(jsonArrayProcedures.Count>2) {
					jsonArrayProcedures.RemoveAt(2);
				}
				jsonArrayProcedures[1]!["ProcLinkType"]=OrthoProcType.Debond.ToString();
				return jsonObject;
			};
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				WindowRig.Get<GridOD>(form,"gridOrthoSchedule").SetSelected(1,true);
				WindowRig.Call(form,"SelectOrthoGridRowsHelper");
				WindowRig.Call(form,"ButDetachProc_Click");
			});
			StringAssert.Contains(listMessages.Single(),"Detach all procedures for the selected rows?");
		}

		[TestMethod]
		public void WhatIsMistyped_IsRefused_WithTheNameOfItsBox() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathEdit]=x => MakeEditPlanned(400);
			foreach((string box,string text,string name) in new[] { ("textTotalFee","5ooo","Fee"),("textSecondaryInsuranceFee","x","Secondary Insurance"),("textPatientFee","3ooo","Patient Portion"),
				("textBandingDate","13/45/2026","Banding Date"),("textExpectedDebondDate","soon","Expected Debond Date"),("textBandingAmount","1x","Banding Amount"),("textBandingPercent","2o","Banding Amount (%)"),
				("textDebondAmount","1x","Debond Amount"),("textDebondPercent","2o","Debond Amount (%)"),("textAllVisitsAmount","1x","All Visits Amount"),("textAllVisitsPercent","120","All Visits Amount (%)"),
				("textVisitCountPlanned","six","Visits Planned"),("textVisitPercent","8,x","Percent per Visit"),("textVisitAmount","4oo","Amount per Visit") })
			{
				List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
					WindowRig.Get<Control>(form,box).Text=text;
					WindowRig.Call(form,"ButSave_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult,name);
				});
				StringAssert.Contains(listMessages.Single(),"'"+name+"'");
			}
			Assert.IsFalse(rig.TakeAsked().Contains("POST"));
		}

		[TestMethod]
		public void TheSameAmountChangedByBoth_IsRefused_AndTheWindowStays() {
			using Rig rig=new Rig(isApi:true);
			decimal visitAmount=400;
			rig.Practice.DictLists[PathEdit]=x => MakeEditPlanned(visitAmount);
			List<string> listMessages=InWindow(() => new FormOrthoCase(false,_patient,_orthoCase.Copy()),"FormOrthoCase_Load",form => {
				visitAmount=250;
				WindowRig.Get<Control>(form,"textVisitAmount").Text="500.00";
				WindowRig.Call(form,"ButSave_Click");
				Assert.AreEqual(DialogResult.None,form.DialogResult);
				Assert.AreEqual("500.00",WindowRig.Get<Control>(form,"textVisitAmount").Text);
			});
			StringAssert.Contains(listMessages.Single(),"This ortho case was changed on another computer (amount per visit).");
			Assert.IsFalse(rig.TakeAsked().Contains("POST"));
		}

		///<summary>The version goes with the save as it is given.</summary>
		[TestMethod]
		public void ASaveWithAVersion_ReadsNothingItself() {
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
