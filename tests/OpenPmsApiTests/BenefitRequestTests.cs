// READS-INS, piece 7 (docs/port-notes/READS-INS.md): the window of a request for benefits and its answer, read once from a scratch database and once from the stand-in of the API: the same texts, lists and page; a
// request that is gone; no answer; a page that the user does not get. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Benefit=OpenPmsDentalBusiness.Benefit;
using Carrier=OpenPmsDentalBusiness.Carrier;
using Clearinghouse=OpenPmsDentalBusiness.Clearinghouse;
using Crud=OpenPmsDentalBusiness.Crud;
using Etrans=OpenPmsDentalBusiness.Etrans;
using EtransMessageText=OpenPmsDentalBusiness.EtransMessageText;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class BenefitRequestTests {
		private const string API="/api/v1";
		private const string LOAD="FormEtrans270Edit_Load";
		private const string PAGE="<html><body>Benefits</body></html>";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static long _planNum;
		private static long _patNum;
		private static long _patNumChild;
		private static Etrans _etransRequest=null!;
		private static Etrans _etransAnswer=null!;
		private static Etrans _etransPage=null!;

		#region The practice
		private static string Get271() {
			return string.Concat("ISA*00*          *00*          *ZZ*OPENPMSAPI     *ZZ*991234567      *261210*0931*^*00501*000000042*0*T*:~","GS*HB*OPENPMSAPI*991234567*20261210*0931*42*X*005010X279A1~","ST*271*0001*005010X279A1~",
				"BHT*0022*11*0001*20261210*093105~","HL*1**20*1~","NM1*PR*2*SYNTHETIC MUTUAL DENTAL*****PI*ZZ123~","HL*2*1*21*1~","NM1*1P*1*SAMPLE*GRACE****XX*1234567893~","HL*3*2*22*0~",
				"NM1*IL*1*SAMPLETON*SAM****MI*SUB0001~","REF*6P*GRP100*SYNTHETIC EMPLOYERS GROUP~","DMG*D8*19800203*F~","DTP*346*D8*20260101~","EB*1*IND*30^35~","EB*C*IND*35***23*50~","EB*A*IND*23^24***27**0.2~",
				"EB*F*IND*35***23*1500~","SE*16*0001~","GE*1*42~","IEA*1*000000042~");
		}

		private static Etrans AddEtrans(EtransType etransType,string text,long clearinghouseNum,long ackEtransNum) {
			long etransMessageTextNum=Crud.EtransMessageTextCrud.Insert(new EtransMessageText { MessageText=text });
			Etrans etrans=new Etrans { Etype=etransType,EtransMessageTextNum=etransMessageTextNum,ClearingHouseNum=clearinghouseNum,AckEtransNum=ackEtransNum,PatNum=_patNumChild,PlanNum=_planNum,Note="",AckCode="",
				DateTimeTrans=new DateTime(2026,12,10,9,31,0) };
			etrans.EtransNum=Crud.EtransCrud.Insert(etrans);
			return Crud.EtransCrud.SelectOne(etrans.EtransNum);
		}

		private static long AddPatient(string fName) {
			return Crud.PatientCrud.Insert(new Patient { LName="Sampleton",FName=fName,Preferred="",PatStatus=PatientStatus.Patient });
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
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			long carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName="Answered Example",Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",CDAnetVersion="",TIN="" });
			_planNum=Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum,GroupNum="GRP7",GroupName="",PlanType="",PlanNote="",TrojanID="",DivisionNo="" });
			_patNum=AddPatient("Sam");
			_patNumChild=AddPatient("Kim");
			Clearinghouse clearinghouse=Clearinghouses.GetFirstOrDefault(x => x.CommBridge==EclaimsCommBridge.ClaimConnect);
			long clearinghouseNum=clearinghouse.ClearinghouseNum;
			_etransPage=AddEtrans(EtransType.HTML,PAGE,clearinghouseNum,0);
			_etransAnswer=AddEtrans(EtransType.BenefitResponse271,Get271(),clearinghouseNum,_etransPage.EtransNum);
			_etransRequest=AddEtrans(EtransType.BenefitInquiry270,"The request",clearinghouseNum,_etransAnswer.EtransNum);
			DataCore.NonQ("UPDATE etrans SET Note='Sample note' WHERE EtransNum="+_etransRequest.EtransNum);
			_etransRequest=Crud.EtransCrud.SelectOne(_etransRequest.EtransNum);
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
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

		private static JsonObject ToText(Etrans etrans,string text) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Etrans>(),etrans);
			jsonObject["MessageText"]=text;
			jsonObject["ETag"]="\"e"+etrans.EtransNum+"\"";
			return jsonObject;
		}

		private static JsonObject MakeEdit(Etrans etrans,string text,Etrans? etransAck,string textAck) {
			return new JsonObject { ["Etrans"]=ToText(etrans,text),["Ack"]=etransAck==null ? null : ToText(etransAck,textAck),["Claim"]=null,["BenefitAnswer"]=null,["IsClaimGone"]=false,["HasErasNotListed"]=false,
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patNumChild) } };
		}

		private static ListWindowRig MakeRig(bool isApi) {
			ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.InsuranceSetup,isApi);
			if(isApi) {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup || x==ApiArea.Patients;
				JsonObject jsonObjectEdit=MakeEdit(_etransRequest,"The request",_etransAnswer,Get271());
				jsonObjectEdit["BenefitAnswer"]=new JsonObject { ["IsGroupNumMatch"]=false,["SubscriberDates"]=new JsonArray(new JsonObject { ["Qualifier"]="346",["DateFrom"]="2026-01-01",["DateTo"]=null }) };
				rig.Kit!.Api.Documents["/etranss/"+_etransRequest.EtransNum+"/Edit"]=jsonObjectEdit;
				rig.Kit.Api.Documents["/etranss/"+_etransPage.EtransNum+"/Edit"]=MakeEdit(_etransPage,PAGE,null,"");
				rig.Practice.DictLists[API+"/insplans"]=x => ListsPractice.MakePage(x,new List<JsonObject> { ApiRowValues.ToJson(ApiRowTables.Get<InsPlan>(),Crud.InsPlanCrud.SelectOne(_planNum)) });
				rig.Practice.DictLists[API+"/insplans/"+_planNum]=x => ApiRowValues.ToJson(ApiRowTables.Get<InsPlan>(),Crud.InsPlanCrud.SelectOne(_planNum));
				rig.Practice.DictLists[API+"/patients"]=x => ListsPractice.MakePage(x,x["PatNums"].Split(',').Select(y => ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),Crud.PatientCrud.SelectOne(long.Parse(y)))).ToList());
			}
			return rig;
		}

		private static FormEtrans270Edit MakeWindow() {
			return new FormEtrans270Edit(1,_planNum,1,true,_patNum,false) { EtransCur=_etransRequest.Copy(),ListBenefits=new List<Benefit>(),PatNumPlan=_patNumChild };
		}
		#endregion The practice

		private static string GetShown(FormEtrans270Edit form) {
			string rows=string.Join("\n",new[] { "gridDates","gridMain","gridBen" }.SelectMany(x => GetRows(WindowRig.Get<GridOD>(form,x))));
			return string.Join("|",form.Text,WindowRig.Get<Control>(form,"textNote").Text,WindowRig.Get<Control>(form,"textCurrentGroupNum").Text,WindowRig.Get<Control>(form,"textResponseGroupNum").Text,
				WindowRig.Get<string>(form,"_htmlResponse"),WindowRig.Get<string>(form,"_msgText"),WindowRig.Get<string>(form,"_msgTextAck"))+"\n"+rows;
		}

		[TestMethod]
		public void ARequestWithItsAnswer_IsTheSame_BothWays() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeRig(i==1);
				InWindow(MakeWindow,LOAD,form => {
					arrayTexts[i]=GetShown(form);
					if(i==1) {
						string[] arrayAsked=rig.TakeAsked().Split('\n');
						CollectionAssert.AreEqual(new[] { "/etranss/"+_etransRequest.EtransNum+"/Edit","/etranss/"+_etransPage.EtransNum+"/Edit" },arrayAsked.Take(2).ToArray(),string.Join("\n",arrayAsked));
						Assert.AreEqual(4,arrayAsked.Length,"the plan and the names after them");
						WindowRig.Call(form,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,form.DialogResult);
						Assert.AreEqual("",rig.TakeAsked(),"a note that was not changed is not saved");
					}
				});
			}
			StringAssert.Contains(arrayTexts[0],": Sampleton, Kim|Sample note|GRP7|GRP100|"+PAGE+"|The request|ISA*");
			Assert.IsTrue(arrayTexts[0].Split('\n').Length>4,"the lists: "+arrayTexts[0]);
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
		}

		///<summary>What the API has read out of the answer goes before the window's own reading of the message.</summary>
		[TestMethod]
		public void TheDatesAndTheGroupNumber_AreTheApis_WhenItSaysThem() {
			foreach(bool isMatch in new[] { true,false }) {
				using ListWindowRig rig=MakeRig(isApi:true);
				JsonObject jsonObjectEdit=MakeEdit(_etransRequest,"The request",_etransAnswer,Get271());
				jsonObjectEdit["BenefitAnswer"]=new JsonObject { ["IsGroupNumMatch"]=isMatch,["SubscriberDates"]=new JsonArray(new JsonObject { ["Qualifier"]="347",["DateFrom"]="2026-12-31",["DateTo"]=null },
					new JsonObject { ["Qualifier"]="291",["DateFrom"]="2026-01-01",["DateTo"]="2026-12-31" },new JsonObject { ["Qualifier"]="346",["DateFrom"]=null,["DateTo"]=null }) };
				rig.Kit!.Api.Documents["/etranss/"+_etransRequest.EtransNum+"/Edit"]=jsonObjectEdit;
				string end=new DateTime(2026,12,31).ToShortDateString();
				InWindow(MakeWindow,LOAD,form => {
					CollectionAssert.AreEqual(new[] { end+"|Plan End",new DateTime(2026,1,1).ToShortDateString()+"-"+end+"|Plan","|Plan Begin" },GetRows(WindowRig.Get<GridOD>(form,"gridDates")));
					Assert.AreEqual(isMatch ? "" : "Mismatched group number.",WindowRig.Get<ErrorProvider>(form,"errorProviderGroupNum").GetError(WindowRig.Get<Control>(form,"textCurrentGroupNum")));
				});
			}
		}

		private static List<DTP271> MakeDates(params string[] arrayDates) {
			X271 x271=new X271(Get271().Replace("DTP*346*D8*20260101~",string.Concat(arrayDates.Select(x => "DTP*"+x+"~"))));
			return x271.GetListDtpSubscriber();
		}

		///<summary>What a payer sends in place of a date is shown as it stands, and goes neither into a note nor into the plan's end. Through the API the window takes no date out of the message.</summary>
		[TestMethod]
		public void ADateThatIsNone_StandsAsItCame_AndIsNotTakenOver() {
			string text=Get271().Replace("DTP*346*D8*20260101~","DTP*346*D8*xxxxxxxx~DTP*347*D8*20261231~DTP*291*RD8*xxxxxxxx-20261231~DTP*307*RD8*20260101~");
			void Store(string message) => DataCore.NonQ("UPDATE etransmessagetext SET MessageText='"+POut.String(message)+"' WHERE EtransMessageTextNum="+_etransAnswer.EtransMessageTextNum);
			using(ListWindowRig rigDatabase=MakeRig(isApi:false)) {
				Store(text);
				try {
					InWindow(MakeWindow,LOAD,form => CollectionAssert.AreEqual(new[] { "xxxxxxxx|Plan Begin",new DateTime(2026,12,31).ToShortDateString()+"|Plan End","xxxxxxxx-20261231|Plan","20260101|Eligibility" },
						GetRows(WindowRig.Get<GridOD>(form,"gridDates"))));
				}
				finally {
					Store(Get271());
				}
			}
			using(ListWindowRig rigApi=MakeRig(isApi:true)) {
				rigApi.Kit!.Api.Documents["/etranss/"+_etransRequest.EtransNum+"/Edit"]=MakeEdit(_etransRequest,"The request",_etransAnswer,text);//it says nothing of the dates
				InWindow(MakeWindow,LOAD,form => Assert.AreEqual(0,GetRows(WindowRig.Get<GridOD>(form,"gridDates")).Count));
			}
			DateTime dateToday=new DateTime(2026,12,29);
			string end=new DateTime(2026,12,31).ToShortDateString();
			List<DTP271> listDTP271s=MakeDates("346*D8*20260101","347*D8*20261231","346*D8*xxxxxxxx","347*D8*xxxxxxxx","348*D8*20261399");
			List<string> listNotes=DTP271.GetNotes(listDTP271s,isDependent:false,"Sampleton, Sam",dateToday,out DateTime datePlanEnd,out string textPlanEnd);
			CollectionAssert.AreEqual(new[] { "As of "+dateToday.ToShortDateString()+" - Sampleton, Sam: Plan Begin, "+new DateTime(2026,1,1).ToShortDateString()+"\n" },listNotes);
			Assert.AreEqual(end,textPlanEnd);
			Assert.AreEqual(new DateTime(2026,12,31),datePlanEnd);
			listNotes=DTP271.GetNotes(listDTP271s,isDependent:true,"Sampleton, Kim",dateToday,out datePlanEnd,out textPlanEnd);
			Assert.AreEqual(2,listNotes.Count);
			StringAssert.EndsWith(listNotes[1],": Plan End, "+end+"\n");
			Assert.AreEqual("",textPlanEnd,"a dependent's answer changes no date of the subscriber's");
			Assert.AreEqual(new DateTime(2026,12,31),datePlanEnd);
			Assert.AreEqual(0,DTP271.GetNotes(MakeDates("347*D8*xxxxxxxx"),isDependent:false,"Sampleton, Sam",dateToday,out datePlanEnd,out textPlanEnd).Count);
			Assert.AreEqual(DateTime.MinValue,datePlanEnd);
			Assert.AreEqual("",textPlanEnd);
		}

		private static JsonObject MakeHistoryRow(Etrans etrans,string fName) {
			return new JsonObject { ["EtransNum"]=etrans.EtransNum,["Etype"]=etrans.Etype.ToString(),["DateTimeTrans"]=PracticeClock.ToApi(etrans.DateTimeTrans)!.Value.ToString("O"),["Note"]=etrans.Note,
				["PatNum"]=etrans.PatNum==0 ? (JsonNode?)null : etrans.PatNum,["PatientName"]=new JsonObject { ["PatNum"]=etrans.PatNum==0 ? _patNum : etrans.PatNum,["LName"]="Sampleton",["FName"]=fName,["Preferred"]="",["MiddleI"]="" } };
		}

		///<summary>Every request of the plan and the subscriber with its patient's name, an old one with the subscriber's; one of another subscriber is not among them. A list that cannot be read closes the window and says why.</summary>
		[TestMethod]
		public void TheHistoryOfRequests_IsTheSame_BothWays() {
			const long INSSUBNUM=77;
			DataCore.NonQ("UPDATE etrans SET InsSubNum="+INSSUBNUM+" WHERE EtransNum="+_etransRequest.EtransNum);
			Etrans etransOld=AddEtrans(EtransType.BenefitInquiry270,"Old",_etransRequest.ClearingHouseNum,0);
			DataCore.NonQ("UPDATE etrans SET InsSubNum="+INSSUBNUM+",PatNum=0,Note='Old note' WHERE EtransNum="+etransOld.EtransNum);
			etransOld=Crud.EtransCrud.SelectOne(etransOld.EtransNum);
			Etrans etransOther=AddEtrans(EtransType.BenefitInquiry270,"Other",_etransRequest.ClearingHouseNum,0);
			try {
				List<string>[] arrayRows=new List<string>[2];
				for(int i=0;i<2;i++) {
					using ListWindowRig rig=MakeRig(i==1);
					if(i==1) {
						rig.Kit!.Api.Documents["/insplans/"+_planNum+"/BenefitRequests"]=new JsonObject { ["Items"]=new JsonArray(MakeHistoryRow(_etransRequest,"Kim"),MakeHistoryRow(etransOld,"Sam")),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patNumChild,_patNum) } };
					}
					InWindow(() => new FormBenefitElectHistory(_planNum,1,INSSUBNUM,_patNum,0,_patNumChild),"FormBenefitElectHistory_Load",form => arrayRows[i]=GetRows(WindowRig.Get<GridOD>(form,"gridMain")));
				}
				string date=_etransRequest.DateTimeTrans.ToShortDateString();//the database gives the time
				CollectionAssert.AreEqual(new[] { date+"|Sampleton, Kim|Sample note",date+"|Sampleton, Sam|Old note" },arrayRows[0]);
				CollectionAssert.AreEqual(arrayRows[0],arrayRows[1]);
				using ListWindowRig rigNone=MakeRig(isApi:true);//the plan is gone
				List<string> listMessages=InWindow(() => new FormBenefitElectHistory(_planNum,1,INSSUBNUM,_patNum,0,_patNumChild),"FormBenefitElectHistory_Load",form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
				Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
			}
			finally {
				DataCore.NonQ("DELETE FROM etrans WHERE EtransNum IN ("+etransOld.EtransNum+","+etransOther.EtransNum+")");
			}
		}

		[TestMethod]
		public void ARequestThatIsGone_SaysSoAndCloses_AndSoDoesNoAnswer() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Kit!.Api.Documents.Remove("/etranss/"+_etransRequest.EtransNum+"/Edit");
			List<string> listMessages=InWindow(MakeWindow,LOAD,form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			StringAssert.Contains(listMessages.Single(),"deleted by another user");
			rig.Kit.Api.Documents["/etranss/"+_etransRequest.EtransNum+"/Edit"]=MakeEdit(_etransRequest,"The request",null,"");
			rig.Practice.IsDown=true;//the plan
			listMessages=InWindow(MakeWindow,LOAD,form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
		}
	}
}
