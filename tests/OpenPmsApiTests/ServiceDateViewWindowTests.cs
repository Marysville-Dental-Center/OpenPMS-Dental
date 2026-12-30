// READS-REPORTS (docs/port-notes/READS-REPORTS.md): the Service Date View window, read once from a scratch database and once from the stand-in of the API: the same rows and title for a patient and for the family;
// what it asks, which is no second opening of the account; and that it follows what changes. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ServiceDateViewWindowTests {
		private const string QUERY="Entries=false&Parts=ServiceDateView";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _adjType;
		private static Patient _anna=null!;
		///<summary>Anna's child.</summary>
		private static Patient _ben=null!;

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Ledger,isApi) {
			}
		}

		#region The practice
		private static Patient AddPatient(string fName,long guarantor) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1984,10,12),Guarantor=guarantor };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			if(guarantor==0) {
				patient.Guarantor=patient.PatNum;
				Crud.PatientCrud.Update(patient);
			}
			return Patients.GetPat(patient.PatNum);
		}

		private static void AddAdjustment(Patient patient,double amount,int day) {
			DateTime date=new DateTime(2026,3,day);
			Crud.AdjustmentCrud.Insert(new Adjustment { PatNum=patient.PatNum,AdjAmt=amount,AdjDate=date,ProcDate=date,DateEntry=date,AdjType=_adjType });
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsServiceDate").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.AllLocal);
			_adjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true)[0].DefNum;
			_anna=AddPatient("Anna",0);
			_ben=AddPatient("Ben",_anna.PatNum);
			AddAdjustment(_anna,120.5,2);
			AddAdjustment(_anna,-20,2);
			AddAdjustment(_ben,33,4);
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

		///<summary>As the service answers: what the program's own query finds, in the words of the specification. AccountModulePartsTests holds the two against each other for every kind of row.</summary>
		private static JsonObject MakeAnswer(Patient patient,Dictionary<string,string> dictQuery) {
			bool isFamily=dictQuery.GetValueOrDefault("IsFamily")=="true";
			List<JsonObject> listItems=RpServiceDateView.GetRows(patient.PatNum,isFamily,new ServiceDateViewOptions()).Where(x => x.RowKind!=ServiceDateViewRowKind.UnallocatedHeading)
				.Select(x => ScreenPractice.ToNode(x.RowKind==ServiceDateViewRowKind.Transaction
					? new AccountModuleServiceDateViewItemsItem { RowType="Unattached",Type="Adjustment",PrimaryKey=x.GetPriKey(),PatNum=x.PatNum,ServiceDate=DateOnly.FromDateTime(x.DateService),
						TransDate=DateOnly.FromDateTime(x.DateTrans),Description=x.Reference,Charge=x.Charge,Credit=x.Credit }
					: new AccountModuleServiceDateViewItemsItem { RowType=x.RowKind==ServiceDateViewRowKind.DayTotal ? "DayTotal" : "OverallTotal",
						ServiceDate=x.RowKind==ServiceDateViewRowKind.DayTotal ? DateOnly.FromDateTime(x.DateService) : (DateOnly?)null,Charge=x.Charge,Credit=x.Credit,InsBal=x.InsBal,AcctBal=x.AcctBal })).ToList();
			Patient[] arrayMembers={ _anna,_ben };
			return new JsonObject {
				["PatNum"]=patient.PatNum,["IsFamily"]=isFamily,["ETags"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(arrayMembers.Select(x => (JsonNode?)x.PatNum).ToArray()) },
				["Family"]=new JsonObject { ["Guarantor"]=_anna.PatNum,["Members"]=ScreenPractice.ToArray(arrayMembers.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),x))) },
				["MemberFacts"]=ScreenPractice.ToArray(arrayMembers.Select(x => ScreenPractice.ToNode(new PatientMemberFacts { PatNum=x.PatNum }))),["OtherPatients"]=new JsonArray(),
				["PatientNote"]=ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),new PatientNote { PatNum=patient.PatNum }),
				["Aging"]=ScreenPractice.ToNode(new AccountModuleAging { PatNum=patient.PatNum,Guarantor=_anna.PatNum }),["InsEstimates"]=new JsonArray(),["Unearned"]=new JsonArray(),["ProblemProcs"]=new JsonArray(),
				["PayPlans"]=new JsonArray(),["RepeatCharges"]=new JsonArray(),
				["Balances"]=ScreenPractice.ToArray(arrayMembers.Select(x => ScreenPractice.ToNode(new AccountModuleBalancesItem { PatNum=x.PatNum }))),
				["ServiceDateView"]=new JsonObject { ["Items"]=ScreenPractice.ToArray(listItems) },
			};
		}

		private static string GetPath(Patient patient) {
			return "/api/v1/accountmodules/"+patient.PatNum;
		}

		///<param name="holdFamily">The answer for the family waits for it.</param>
		private static void Serve(Rig rig,ManualResetEventSlim? holdFamily=null) {
			foreach(Patient patient in new[] { _anna,_ben }) {
				rig.Practice.DictLists[GetPath(patient)]=x => {
					if(x.ContainsKey("IsFamily")) {
						holdFamily?.Wait(TimeSpan.FromSeconds(20));
					}
					return MakeAnswer(patient,x);
				};
			}
		}

		[TestMethod]
		public void PatientAndFamily_AsFromTheDatabase() {
			List<string>[] arrayShown={ new List<string>(),new List<string>() };
			for(int i=0;i<2;i++) {
				bool isApi=i==1;
				List<string> listShown=arrayShown[i];
				using ManualResetEventSlim holdFamily=new ManualResetEventSlim();
				using Rig rig=new Rig(isApi);
				if(isApi) {
					Serve(rig,holdFamily);
				}
				List<string> listMessages=InWindow(() => new FormRpServiceDateView(_ben.PatNum,isFamily:false),"FormRpServiceDate_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					void Note(string rowLast) {
						WaitUntil(() => grid.ListGridRows.Count>0 && ((ServiceDateViewRow)grid.ListGridRows[^1].Tag).Reference==rowLast,"the rows");
						listShown.Add(form.Text);
						listShown.AddRange(GetRows(grid));
					}
					Note(ServiceDateViews.REFERENCE_PATIENT_TOTAL);
					form.SetPatient(_anna.PatNum,isFamily:true);
					if(isApi) {//what stands there is still of the patient before
						WindowRig.Call(form,"butPrint_Click");
						WindowRig.Call(form,"butSavePDFToImages_Click");
						holdFamily.Set();
					}
					Note(ServiceDateViews.REFERENCE_FAMILY_TOTAL);
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkDetailedView").Checked=false;
					WindowRig.Call(form,"FillGrid");
					Note(ServiceDateViews.REFERENCE_FAMILY_TOTAL);
				});
				Assert.AreEqual(isApi ? 2 : 0,listMessages.Count,string.Join("\n",listMessages));
			}
			CollectionAssert.AreEqual(arrayShown[0],arrayShown[1],"Database:\n"+string.Join("\n",arrayShown[0])+"\nAPI:\n"+string.Join("\n",arrayShown[1]));
			Assert.AreEqual("Service Date View - Ben Sampleton",arrayShown[1][0]);
			CollectionAssert.Contains(arrayShown[1],"Service Date View - Anna Sampleton (Family)");
			Assert.IsTrue(arrayShown[1].Any(x => x.Contains("120.50")) && arrayShown[1].Any(x => x.Contains("33.00")),string.Join("\n",arrayShown[1]));
		}

		///<summary>The module has opened the account; the window beside it writes no second line in the audit trail, and shows by itself what was changed.</summary>
		[TestMethod]
		public void ItIsNoSecondOpening_AndFollowsWhatChanges() {
			using Rig rig=new Rig(isApi:true);
			Serve(rig);
			InWindow(() => new FormRpServiceDateView(_anna.PatNum,isFamily:true),"FormRpServiceDate_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count>0,"the rows");
				Assert.AreEqual("reread",string.Join(",",rig.Kit!.Server.GetRequests().Select(x => x.GetHeader("Openpms-Background"))));
				Assert.AreEqual("/accountmodules/"+_anna.PatNum+"?IsFamily=true&"+QUERY,rig.TakeAsked());
				int countRows=grid.ListGridRows.Count;
				WindowRig.Call(form,"FillGrid");
				Pump();
				Assert.AreEqual("",rig.TakeAsked(),"other columns or details need no call");
				AddAdjustment(_ben,-5,6);
				try {
					rig.Happens("adjustment.created",_ben.PatNum);
					WaitUntil(() => grid.ListGridRows.Count>countRows,"the new adjustment");
					countRows=grid.ListGridRows.Count;
					rig.TakeAsked();
					WindowRig.Call(form,"butRefresh_Click");
					WaitUntil(() => rig.Kit.Server.GetRequests().Count>0,"Refresh asks");
					WaitUntil(() => grid.ListGridRows.Count==countRows,"the rows again");
				}
				finally {
					OpenPmsDentalBusiness.DataCore.NonQ("DELETE FROM adjustment WHERE AdjDate='2026-03-06'");
				}
			});
		}

		[TestMethod]
		public void SwitchedOff_TheDatabaseAnswers() {
			Assert.IsFalse(ApiRouting.IsReadInThisBuild(ApiArea.Ledger));
		}
	}
}
