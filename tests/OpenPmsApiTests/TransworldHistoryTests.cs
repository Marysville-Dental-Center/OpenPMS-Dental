// READS-RECALLS, section 8 (docs/port-notes/READS-RECALLS.md): the messages to the collection agency, read once from a scratch database and once from the stand-in of the API: the same cells; what is asked for each
// filter; the message of the row that is chosen; a list in two pages. Synthetic data only.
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
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PatientLists;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Clinic=OpenPmsDentalBusiness.Clinic;
using Crud=OpenPmsDentalBusiness.Crud;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TransworldHistoryTests {
		private const string HISTORY="/api/v1/transworld/history";
		private const string LOAD="FormTsiHistory_Load";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static long _clinicNum;
		private static long _clinicNumHidden;
		private static readonly Dictionary<string,Patient> _dictPatients=new Dictionary<string,Patient>();
		///<summary>In the window's order: the newest first, then by number.</summary>
		private static List<TsiTransLog> _listTsiTransLogs=new List<TsiTransLog>();

		#region The practice
		private static void AddPatient(string fName,long clinicNum) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,Preferred="",PatStatus=PatientStatus.Patient,ClinicNum=clinicNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE PatNum="+patient.PatNum);
			_dictPatients[fName]=patient;
		}

		private static void AddLog(string fName,TsiTransType tsiTransType,long clinicNum,string message,int minutes,TsiFKeyType tsiFKeyType=TsiFKeyType.None,long patNum=0) {
			long tsiTransLogNum=Crud.TsiTransLogCrud.Insert(new TsiTransLog { PatNum=patNum>0 ? patNum : _dictPatients[fName].PatNum,TransType=tsiTransType,ClinicNum=clinicNum,ClientId="A1B2",RawMsgText=message,TransJson="",
				TransAmt=12.5,AccountBalance=80,FKeyType=tsiFKeyType });
			DataCore.NonQ("UPDATE tsitranslog SET TransDateTime="+POut.DateT(DateTime.Today.AddMinutes(minutes))+" WHERE TsiTransLogNum="+tsiTransLogNum);
		}

		private static string MakePlacement(string ssn,string birthdate) {
			string[] arrayFields=TsiMsgConstructor.GetPlacementFileHeader().Split('|').Select(x => x=="DEBTOR SSN" ? ssn : x=="DEBTOR DATE OF BIRTH" ? birthdate : "f").ToArray();
			return string.Join("|",arrayFields);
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
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			_clinicNum=Crud.ClinicCrud.Insert(new Clinic { Abbr="North",Description="North" });
			_clinicNumHidden=Crud.ClinicCrud.Insert(new Clinic { Abbr="Closed",Description="Closed",IsHidden=true });
			AddPatient("Anna",_clinicNum);
			AddPatient("Bob",_clinicNumHidden);
			AddLog("Anna",TsiTransType.PL,_clinicNum,MakePlacement("000123456","02031980"),30);
			AddLog("Anna",TsiTransType.PP,0,"A1B2|1|PP|12292026|12.50|67.50",20);//without a clinic: its guarantor's
			AddLog("Bob",TsiTransType.SS,_clinicNumHidden,"A1B2|2|SS|12292026|0.00|80.00",10);
			AddLog("Anna",TsiTransType.None,_clinicNum,TsiTransLogs.GetTextNotSent(TsiTransType.None,TsiFKeyType.PaySplit),10,TsiFKeyType.PaySplit);
			AddLog("",TsiTransType.CN,0,"A1B2|3|CN|12292026|0.00|80.00",5,patNum:9000009);//a patient who is gone
			Cache.Refresh(InvalidType.AllLocal);
			_listTsiTransLogs=TsiTransLogs.GetAll();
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
			FormOpenDental.PatNumCur=0;//the window opens with this patient's family; another class can have left one
		}

		private static ListWindowRig MakeRig(bool isApi) {
			ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.Patients,isApi);
			if(isApi) {
				rig.Practice.DictLists[HISTORY]=x => MakeHistory(x,1000);
			}
			return rig;
		}

		private static JsonObject MakeHistory(Dictionary<string,string> dictQuery,int countPage) {
			List<TsiTransLog> listTsiTransLogs=_listTsiTransLogs.FindAll(x => !dictQuery.TryGetValue("TransTypes",out string? types) || types.Split(',').Contains(x.TransType.ToString()));
			int offset=int.Parse(dictQuery.GetValueOrDefault("Offset","0"));
			return new JsonObject { ["TotalCount"]=listTsiTransLogs.Count,["ClientIds"]=new JsonArray("A1B2","OLD9"),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },
				["Items"]=new JsonArray(listTsiTransLogs.Skip(offset).Take(countPage).Select(x => {
					Patient? patient=_dictPatients.Values.FirstOrDefault(y => y.PatNum==x.PatNum);
					long clinicNum=x.ClinicNum>0 ? x.ClinicNum : patient?.ClinicNum??0;
					return (JsonNode)ScreenPractice.ToNode(new SystemTransworldHistoryRow { TsiTransLogNum=x.TsiTransLogNum,PatNum=x.PatNum,ClinicNum=clinicNum==0 ? (long?)null : clinicNum,TransType=x.TransType.ToString(),
						PatientName=patient==null ? null : new SystemPatientName { LName=patient.LName,FName=patient.FName },TransDateTime=new DateTimeOffset(x.TransDateTime),ServiceType=x.ServiceType.ToString(),
						ServiceCode=x.ServiceCode.ToString(),ClientId=x.ClientId,TransAmt=(decimal)x.TransAmt,AccountBalance=(decimal)x.AccountBalance,FKeyType=x.FKeyType.ToString() });
				}).ToArray()) };
		}

		private static JsonObject MakeMessage(TsiTransLog tsiTransLog,bool isHidden) {
			bool isPlacement=tsiTransLog.TransType==TsiTransType.PL;
			string[] arrayNames=(isPlacement ? TsiMsgConstructor.GetPlacementFileHeader() : TsiMsgConstructor.GetUpdateFileHeader()).Split('|');
			string[] arrayValues=tsiTransLog.TransType==TsiTransType.None ? new string[0] : tsiTransLog.RawMsgText.Split('|');
			return new JsonObject { ["TsiTransLogNum"]=tsiTransLog.TsiTransLogNum,["Fields"]=new JsonArray(arrayValues.Select((x,i) => {
				bool isFieldHidden=isHidden && isPlacement && arrayNames[i].StartsWith("DEBTOR ") && (arrayNames[i].EndsWith("SSN") || arrayNames[i].EndsWith("BIRTH"));
				return (JsonNode)new JsonObject { ["Name"]=arrayNames[i],["Value"]=isFieldHidden ? null : x,["IsHidden"]=isFieldHidden };
			}).ToArray()) };
		}
		#endregion The practice

		///<summary>The window opens with the clinic that is worked in, here none.</summary>
		private static void ChooseAllClinics(FormTsiHistory form) {
			WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
		}

		[TestMethod]
		public void TheMessages_AreTheSame_BothWays() {
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormTsiHistory(),LOAD,"gridMain","butRefresh_Click",form => ChooseAllClinics(form),HISTORY,x => MakeHistory(x,1000));
			Assert.AreEqual(5,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Sampleton, Anna|North|");
			StringAssert.StartsWith(listRows[1],"Sampleton, Anna|North|","without a clinic of its own: its guarantor's, as the clinic filter takes it");
			StringAssert.StartsWith(listRows[2],"Sampleton, Bob|Closed|","All is a clinic that is hidden by now too");
			StringAssert.StartsWith(listRows[4],"|"+Clinics.GetPracticeAsClinicZero().Abbr+"|","who is gone has no name and no clinic");
			Assert.AreEqual("/transworld/history?DateFrom="+DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd")+"&DateTo="+DateTime.Today.ToString("yyyy-MM-dd"),asked);
		}

		private static void Click(FormTsiHistory form,int row) {
			GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
			grid.SetAll(false);
			grid.SetSelected(row,true);
			WindowRig.CallWith(form,"gridMain_CellClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
		}

		///<summary>With a filter that leaves rows out, a row's message was that of another row.</summary>
		[TestMethod]
		public void TheRowChosen_HasItsOwnMessage_AlsoWithAFilter_BothWays() {
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeRig(isApi:i==1);
				foreach(TsiTransLog tsiTransLog in _listTsiTransLogs) {
					rig.Kit?.Api.Documents.Add("/transworld/history/"+tsiTransLog.TsiTransLogNum+"/Message",MakeMessage(tsiTransLog,isHidden:false));
				}
				InWindow(() => new FormTsiHistory(),LOAD,form => {
					ChooseAllClinics(form);
					WindowRig.Call(form,"butRefresh_Click");
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==5,"the list");
					string message=WindowRig.Get<RichTextBox>(form,"textRawMsg").Text;
					Assert.AreEqual("",message);
					for(int row=0;row<5;row++) {
						Click(form,row);
						Assert.AreEqual(_listTsiTransLogs[row].RawMsgText,WindowRig.Get<RichTextBox>(form,"textRawMsg").Text,"row "+row);
					}
					OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboTransTypes");
					comboBox.IsAllSelected=false;
					comboBox.SetSelectedKey<TsiTransType>((long)TsiTransType.SS,x => (long)x);
					rig.Kit?.Server.ClearRequests();
					WindowRig.Call(form,"comboBoxMultiTransTypes_SelectionChangeCommitted");
					WaitUntil(() => grid.ListGridRows.Count==1,"the list by its kind");
					Click(form,0);
					Assert.AreEqual("A1B2|2|SS|12292026|0.00|80.00",WindowRig.Get<RichTextBox>(form,"textRawMsg").Text);
					if(i==1) {
						StringAssert.Contains(rig.TakeAsked(),"&TransTypes=SS");
					}
				});
			}
		}

		[TestMethod]
		public void WhatIsHidden_IsAMaskInItsPlace() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Kit!.Api.Documents.Add("/transworld/history/"+_listTsiTransLogs[0].TsiTransLogNum+"/Message",MakeMessage(_listTsiTransLogs[0],isHidden:true));
			string message=TransworldHistoryReads.GetMessage(_listTsiTransLogs[0]);
			Assert.AreEqual(MakePlacement("xxxxxxxx","xxxxxxxx"),message);
		}

		///<summary>The answer says how many there are, and not where the next page is.</summary>
		[TestMethod]
		public void AListInPages_IsDrawnWithAllOfThem() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[HISTORY]=x => MakeHistory(x,2);
			InWindow(() => new FormTsiHistory(),LOAD,form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count>0,"the list");
				Assert.AreEqual(5,grid.ListGridRows.Count);
				string[] arrayAsked=rig.TakeAsked().Split('\n').Where(x => x.StartsWith("/transworld/history?")).ToArray();
				Assert.AreEqual(3,arrayAsked.Length,string.Join("\n",arrayAsked));
				Assert.AreEqual(5,new TransworldHistoryData(InsuranceLists.ReadNow(TransworldHistoryReads.Ask(DateTime.Today.AddDays(-1),DateTime.Today,null,0,new List<string>(),new List<TsiTransType>(),new List<string>())))
					.ListTsiTransLogs.Count,"whoever waits for the list gets all of them too");
				CollectionAssert.AreEqual(new[] { arrayAsked[0]+"&Offset=2",arrayAsked[0]+"&Offset=4" },arrayAsked.Skip(1).ToArray());
				Assert.AreEqual(1,Enumerable.Range(0,WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboClientIDs").Items.Count)
					.Count(x => WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboClientIDs").Items.GetTextShowingAt(x)=="OLD9 (no longer used)"));
			});
		}

		[TestMethod]
		public void EveryFilter_IsAskedFor() {
			string Ask(ApiListQuestion apiListQuestion) => string.Join("&",apiListQuestion.MakeCall().Query!.Select(x => x.Key+"="+x.Value));
			Assert.AreEqual("DateFrom=1880-01-01&DateTo=2026-12-29&ClinicNums=0,3&FamilyOf=7&ClientIds=A1B2,OLD9&TransTypes=PL,None&AccountStatuses=Active,Inactive",Ask(TransworldHistoryReads.Ask(DateTime.MinValue,
				new DateTime(2026,12,29),new List<long> { 3,0 },7,new List<string> { "A1B2","OLD9" },new List<TsiTransType> { TsiTransType.PL,TsiTransType.None },new List<string> { "Active","Inactive" })));
		}
	}
}
