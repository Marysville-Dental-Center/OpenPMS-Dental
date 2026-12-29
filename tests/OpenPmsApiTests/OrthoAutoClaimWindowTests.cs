// READS-ORTHO, part 3 (docs/port-notes/READS-ORTHO.md): the list of automatic ortho claims, read once from a scratch database and once from the stand-in of the API: the same cells, for all clinics and for one;
// what it asks; what stays chosen; and what an earlier try left, one question for all rows. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using GroupNoteTests;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using static OpenPmsApi.Tests.ListWindowRig;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OrthoAutoClaimWindowTests {
		private const string ORTHO_DUE="/api/v1/patplans/OrthoDue";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateDue=DateTime.Today.AddDays(-3);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _codeNumAuto;
		private static Clinic _clinicNorth=null!;
		private static Clinic _clinicSouth=null!;
		private static readonly List<Due> _listDues=new List<Due>();

		///<summary>One coverage that is due, with the facts that the answer has of it.</summary>
		private sealed class Due {
			public Patient Patient=null!;
			public PatPlan PatPlan=null!;
			public InsSub InsSub=null!;
			public Procedure? Banding;
			public int MonthsTreat;
			public int SentCount;
			public DateTime DateLastSent;
		}

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Claims,isApi) {
			}
		}

		#region The practice
		private static long GetCodeNum(string procCode) {
			ProcedureCode? procedureCode=Crud.ProcedureCodeCrud.SelectOne("SELECT * FROM procedurecode WHERE ProcCode='"+POut.String(procCode)+"'");
			return procedureCode?.CodeNum??Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=procCode,Descript="Example",AbbrDesc="Ex",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
		}

		private static Clinic AddClinic(string abbr,int itemOrder) {
			Clinic clinic=new Clinic { Description=abbr+" clinic",Abbr=abbr,ItemOrder=itemOrder };
			clinic.ClinicNum=Crud.ClinicCrud.Insert(clinic);
			return clinic;
		}

		///<summary>monthsOverride -1 for the practice's own number of months; dateBanding null for none.</summary>
		private static void AddDue(string lName,int monthsOverride,DateTime? dateBanding,long clinicNum,params DateTime[] arrayDatesSent) {
			long provNum=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum;
			Patient patient=new Patient { LName=lName,FName="Pat",PatStatus=PatientStatus.Patient,PriProv=provNum,BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			DataCore.NonQ("INSERT INTO patientnote (PatNum,OrthoMonthsTreatOverride) VALUES ("+POut.Long(patient.PatNum)+","+POut.Int(monthsOverride)+")");
			long carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName="Sample Dental of "+lName });
			long planNum=Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum,OrthoType=OrthoClaimType.InitialPlusPeriodic });
			InsSub insSub=new InsSub { PlanNum=planNum,Subscriber=patient.PatNum,SubscriberID="S-"+lName };
			insSub.InsSubNum=Crud.InsSubCrud.Insert(insSub);
			PatPlan patPlan=new PatPlan { PatNum=patient.PatNum,InsSubNum=insSub.InsSubNum,Ordinal=1,OrthoAutoNextClaimDate=_dateDue };
			patPlan.PatPlanNum=Crud.PatPlanCrud.Insert(patPlan);
			Procedure? banding=null;
			if(dateBanding!=null) {
				banding=new Procedure { PatNum=patient.PatNum,CodeNum=GetCodeNum("D8080"),ProcStatus=ProcStat.C,ProcDate=dateBanding.Value,ProcFee=4000,ProvNum=provNum,ClinicNum=clinicNum,UnitQty=1 };
				banding.ProcNum=Crud.ProcedureCrud.Insert(banding);
			}
			foreach(DateTime dateSent in arrayDatesSent) {
				long procNum=Crud.ProcedureCrud.Insert(new Procedure { PatNum=patient.PatNum,CodeNum=_codeNumAuto,ProcStatus=ProcStat.C,ProcDate=dateSent,ProvNum=provNum,ClinicNum=clinicNum,UnitQty=1 });
				long claimNum=Crud.ClaimCrud.Insert(new Claim { PatNum=patient.PatNum,DateService=dateSent,DateSent=dateSent,ClaimType="P",ClaimStatus="S",PlanNum=planNum,InsSubNum=insSub.InsSubNum,ProvTreat=provNum,
					ProvBill=provNum,ClinicNum=clinicNum });
				Crud.ClaimProcCrud.Insert(new ClaimProc { ClaimNum=claimNum,PatNum=patient.PatNum,ProcNum=procNum,PlanNum=planNum,InsSubNum=insSub.InsSubNum,ProvNum=provNum,ClinicNum=clinicNum,
					Status=ClaimProcStatus.NotReceived,ProcDate=dateSent });
			}
			_listDues.Add(new Due { Patient=patient,PatPlan=patPlan,InsSub=insSub,Banding=banding,MonthsTreat=monthsOverride==-1 ? 24 : monthsOverride,SentCount=arrayDatesSent.Length,
				DateLastSent=arrayDatesSent.DefaultIfEmpty().Max() });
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsOrthoAuto").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
			_codeNumAuto=GetCodeNum("D8670.auto");
			DataCore.NonQ("UPDATE preference SET ValueString='"+POut.Long(_codeNumAuto)+"' WHERE PrefName='OrthoAutoProcCodeNum'");
			DataCore.NonQ("UPDATE preference SET ValueString='24' WHERE PrefName='OrthoDefaultMonthsTreat'");
			DataCore.NonQ("UPDATE preference SET ValueString='' WHERE PrefName='OrthoPlacementProcsList'");
			_clinicNorth=AddClinic("North",0);
			_clinicSouth=AddClinic("South",1);
			Cache.Refresh(InvalidType.AllLocal);
			_listDues.Clear();
			AddDue("Alder",-1,DateTime.Today.AddMonths(-7),_clinicNorth.ClinicNum,DateTime.Today.AddMonths(-4),DateTime.Today.AddMonths(-1));
			AddDue("Birch",18,DateTime.Today.AddMonths(-2),_clinicSouth.ClinicNum);
			AddDue("Cedar",-1,null,0);//its banding is gone
			Cache.Refresh(InvalidType.AllLocal);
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

		private static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		private static OrthoAutoClaim MakeItem(Due due) {
			long clinicNum=due.Banding?.ClinicNum??0;
			return new OrthoAutoClaim { PatNum=due.Patient.PatNum,LName=due.Patient.LName,FName=due.Patient.FName,CarrierName="Sample Dental of "+due.Patient.LName,PatPlanNum=due.PatPlan.PatPlanNum,Ordinal=1,
				InsSubNum=due.InsSub.InsSubNum,PlanNum=due.InsSub.PlanNum,OrthoAutoNextClaimDate=DateOnly.FromDateTime(due.PatPlan.OrthoAutoNextClaimDate),MonthsTreat=due.MonthsTreat,CodeNum=_codeNumAuto,
				DateBanding=due.Banding==null ? null : ToDate(due.Banding.ProcDate),ProvNum=due.Banding?.ProvNum,ClinicNum=clinicNum==0 ? (long?)null : clinicNum,SentCount=due.SentCount,
				DateLastSent=ToDate(due.DateLastSent),ETag="\"p"+due.PatPlan.PatPlanNum+"\"" };
		}

		///<summary>As the service filters: by ClinicNums, 0 for none, and by PatPlanNums.</summary>
		private static JsonObject MakeList(Dictionary<string,string> dictQuery,Func<Due,OrthoAutoClaim>? funcMake=null) {
			List<OrthoAutoClaim> listItems=_listDues.Select(funcMake??MakeItem).ToList();
			foreach((string name,Func<OrthoAutoClaim,long> funcGet) in new (string,Func<OrthoAutoClaim,long>)[] { ("ClinicNums",x => x.ClinicNum??0),("PatPlanNums",x => x.PatPlanNum) }) {
				if(dictQuery.TryGetValue(name,out string? values)) {
					HashSet<long> hashSetNums=values.Split(',').Select(x => long.Parse(x,CultureInfo.InvariantCulture)).ToHashSet();
					listItems.RemoveAll(x => !hashSetNums.Contains(funcGet(x)));
				}
			}
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,listItems.Select(x => ScreenPractice.ToNode(x)).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(listItems.Select(x => x.PatNum).ToList()) };
			return jsonObject;
		}

		private static void Choose(FormOrthoAutoClaims form,long? clinicNum) {
			ComboBoxClinicPicker comboClinics=WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics");
			if(clinicNum==null) {
				comboClinics.IsAllSelected=true;
			}
			else {
				comboClinics.ClinicNumSelected=clinicNum.Value;
			}
		}

		[TestMethod]
		public void TheList_IsTheSame_ForAllClinicsAndForOne() {
			foreach((long? clinicNum,string names,string query) in new[] { ((long?)null,"Alder,Birch,Cedar",""),(_clinicSouth.ClinicNum,"Birch","?ClinicNums="+_clinicSouth.ClinicNum) }) {
				(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormOrthoAutoClaims(),"FormAutoOrtho_Load","gridMain","FillGrid",x => Choose(x,clinicNum),ORTHO_DUE,x => MakeList(x));
				Assert.AreEqual(names,string.Join(",",listRows.Select(x => x.Split(',')[0])));
				Assert.IsTrue(asked=="" || asked=="/patplans/OrthoDue"+query,asked);//the first is what the window asked when it was opened
				if(clinicNum==null) {
					string[] arrayAlder=listRows[0].Split('|');
					Assert.AreEqual("24",arrayAlder[2]);
					Assert.AreEqual("2",arrayAlder[5]);
					Assert.AreEqual(DateTime.Today.AddMonths(-1).ToShortDateString(),arrayAlder[6]);
					Assert.AreEqual("",listRows[1].Split('|')[5],"No claim yet: empty, not 0.");
					Assert.AreEqual("",listRows[2].Split('|')[3],"No banding.");
				}
			}
		}

		[TestMethod]
		public void TheWindow_AsksOnce_AndRowsStayWhereTheyAre() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ORTHO_DUE]=x => MakeList(x);
			InWindow(() => new FormOrthoAutoClaims(),"FormAutoOrtho_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				Choose(form,null);
				WindowRig.Call(form,"FillGrid");
				WaitUntil(() => grid.ListGridRows.Count==3,"the list");
				Pump();
				grid.SetSelected(1,true);
				rig.TakeAsked();
				rig.Happens("patplan.updated",_listDues[0].Patient.PatNum);
				Pump(300);
				Assert.AreEqual("",rig.TakeAsked(),"The list does not move under the hands of who chooses.");
				StringAssert.Contains(grid.Title,"something changed");
				WindowRig.Call(form,"Reads_AskAgain");//as after the claims
				WaitUntil(() => rig.Kit!.Server.GetRequests().Count>0,"the question");
				Pump(300);
				Assert.AreEqual(3,grid.ListGridRows.Count);
				Assert.IsFalse(grid.Title.Contains("something changed"),grid.Title);
				CollectionAssert.AreEqual(new[] { 1 },grid.SelectedIndices);
				Assert.AreEqual("/patplans/OrthoDue",rig.TakeAsked());
			});
		}

		///<summary>One question for all rows: made already, not begun, and due on another day than the row says.</summary>
		[TestMethod]
		public void WhatAnEarlierTryLeft_IsOneQuestionForAllRows() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ORTHO_DUE]=x => MakeList(x,due => {
				OrthoAutoClaim orthoAutoClaim=MakeItem(due);
				orthoAutoClaim.HasClaim=due==_listDues[0];
				if(due==_listDues[2]) {
					orthoAutoClaim.OrthoAutoNextClaimDate=orthoAutoClaim.OrthoAutoNextClaimDate.AddMonths(1);
				}
				return orthoAutoClaim;
			});
			Dictionary<long,OrthoAutoEarlier> dictEarlier=OrthoAutoClaimReads.GetEarlier(_listDues.ToDictionary(x => x.PatPlan.PatPlanNum,x => _dateDue));
			Assert.AreEqual("/patplans/OrthoDue?PatPlanNums="+string.Join(",",_listDues.Select(x => x.PatPlan.PatPlanNum))+"&Limit=3",rig.TakeAsked());
			Assert.IsTrue(dictEarlier[_listDues[0].PatPlan.PatPlanNum].HasClaim);
			Assert.IsFalse(dictEarlier[_listDues[1].PatPlan.PatPlanNum].HasClaim);
			Assert.IsNull(dictEarlier[_listDues[1].PatPlan.PatPlanNum].Procedure);
			Assert.IsFalse(dictEarlier.ContainsKey(_listDues[2].PatPlan.PatPlanNum),"Moved on meanwhile.");
		}

		[TestMethod]
		public void AnAnswerThatCannotBeRead_IsRefused() {
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => OrthoAutoClaimReads.Read(new JsonObject { ["Items"]="none" }));
			Assert.AreEqual("invalid_answer",apiException.Code);
		}
	}
}
