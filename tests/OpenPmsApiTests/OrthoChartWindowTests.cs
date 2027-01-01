// READS-ORTHO, part 1 (docs/port-notes/READS-ORTHO.md, part 9): the Ortho Chart, read once from a scratch database and once from the stand-in of the API: the same texts, rows and buttons; what each kind of opening
// asks; who is drawn anew when something changes, and who is not; the chart taken by somebody else; and a patient who is gone. Synthetic data only.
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
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using PatField=OpenPmsDentalBusiness.PatField;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OrthoChartWindowTests {
		private const long USER_OTHER=987;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private static PatField _patField=null!;

		///<summary>What the service has stored of the chart.</summary>
		private sealed class Stored {
			public List<OrthoChartRow> ListRows=OrthoChartRows.GetAllForPatient(_patient.PatNum);
			public string Holder="Free";
			public long? UserNum;
			public string PatStatus="Patient";
			public bool IsMerged;

			public JsonObject Make() {
				JsonObject jsonObject=ScreenPractice.ToNode(new OrthoChartWindow { PatNum=_patient.PatNum,Lock=new OrthoChartLock { PatNum=_patient.PatNum,Holder=Holder,UserNum=UserNum },
					Ortho=new OrthoChartWindowOrtho { MonthsTotal=24 },
					Patient=new OrthoChartWindowPatient { PatNum=_patient.PatNum,LName=_patient.LName,FName=_patient.FName,Guarantor=_patient.PatNum,PatStatus=PatStatus,IsMerged=IsMerged,PriProv=_patient.PriProv },
					Rows=ListRows.Select(x => new OrthoChartRowWhole { OrthoChartRowNum=x.OrthoChartRowNum,PatNum=x.PatNum,DateTimeService=PracticeClock.ToApi(x.DateTimeService),ProvNum=x.ProvNum,UserNum=x.UserNum,
						Signature=x.Signature??"",Cells=x.ListOrthoCharts.Select(y => new ApiOrthoChart { OrthoChartNum=y.OrthoChartNum,OrthoChartRowNum=x.OrthoChartRowNum,PatNum=x.PatNum,FieldName=y.FieldName,
							FieldValue=y.FieldValue }).ToList() }).ToList() });
				jsonObject["PatFields"]=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<PatField>(),_patField));
				return jsonObject;
			}

			public void Add(DateTime date,string value) {
				OrthoChartRow orthoChartRow=new OrthoChartRow { OrthoChartRowNum=5000+ListRows.Count,PatNum=_patient.PatNum,DateTimeService=date,ProvNum=_patient.PriProv,Signature="" };
				if(value!="") {
					orthoChartRow.ListOrthoCharts.Add(new OrthoChart { OrthoChartNum=7000+ListRows.Count,OrthoChartRowNum=orthoChartRow.OrthoChartRowNum,PatNum=_patient.PatNum,FieldName="Wire",FieldValue=value });
				}
				ListRows.Add(orthoChartRow);
			}
		}

		private sealed class Rig:ListWindowRig {
			public readonly Stored Stored=new Stored();
			public JsonObject? BodySaved;

			public Rig(bool isApi):base(_dbName,ApiArea.Clinical,isApi) {
				if(!isApi) {
					return;
				}
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Clinical || x==ApiArea.Patients;//the lock is of the patient's note
				Practice.DictLists[PathChart]=x => Stored.Make();
				Practice.PathInSaves=PathChart;
				Kit!.Api.Serve(ApiOperations.SetOrthoChartLock,call => {
					Stored.Holder=(string)call.Body["Holder"]!;
					Stored.UserNum=Stored.Holder=="User" ? Security.CurUser.UserNum : (long?)null;
					return new JsonObject { ["PatNum"]=_patient.PatNum,["Holder"]=Stored.Holder,["UserNum"]=Stored.UserNum };
				});
				Kit.Api.Serve(ApiOperations.StartOrthoChartDay,call => {
					Stored.Add(DateTime.Today,"");
					return new JsonObject { ["PatNum"]=_patient.PatNum,["Rows"]=new JsonArray() };
				});
				Kit.Api.Serve(ApiOperations.SaveOrthoChart,call => {
					BodySaved=call.Body.DeepClone().AsObject();
					return new JsonObject { ["PatNum"]=_patient.PatNum,["Rows"]=new JsonArray() };
				});
			}
		}

		#region The practice
		private static string PathChart => "/api/v1/patients/"+_patient.PatNum+"/OrthoChart";

		private static void AddRow(DateTime date,params (string name,string value)[] arrayCells) {
			long orthoChartRowNum=Crud.OrthoChartRowCrud.Insert(new OrthoChartRow { PatNum=_patient.PatNum,DateTimeService=date,ProvNum=_patient.PriProv,Signature="" });
			foreach((string name,string value) in arrayCells) {
				Crud.OrthoChartCrud.Insert(new OrthoChart { OrthoChartRowNum=orthoChartRowNum,PatNum=_patient.PatNum,DateService=date.Date,FieldName=name,FieldValue=value });
			}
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsOrthoChart").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.OrthoCaseInfoInOrthoChart,true);
			DataCore.NonQ("UPDATE preference SET ValueString='24' WHERE PrefName='OrthoDefaultMonthsTreat'");
			DataCore.NonQ("DELETE FROM orthocharttab");
			DataCore.NonQ("DELETE FROM orthocharttablink");
			long[] arrayTabs=new[] { "Visits","Start" }.Select((x,i) => Crud.OrthoChartTabCrud.Insert(new OrthoChartTab { TabName=x,ItemOrder=i })).ToArray();
			string[] arrayColumns={ "Wire","Elastics","Hygiene" };
			for(int i=0;i<arrayColumns.Length;i++) {
				long displayFieldNum=Crud.DisplayFieldCrud.Insert(new DisplayField("",100,DisplayFieldCategory.OrthoChart) { Description=arrayColumns[i],ItemOrder=i,PickList="",DescriptionOverride="" });
				Crud.OrthoChartTabLinkCrud.Insert(new OrthoChartTabLink { OrthoChartTabNum=arrayTabs[i<2 ? 0 : 1],DisplayFieldNum=displayFieldNum,ItemOrder=i });
			}
			Crud.PatFieldDefCrud.Insert(new PatFieldDef { FieldName="Retainer",FieldType=PatFieldType.Text,ItemOrder=0,PickList="" });
			Cache.Refresh(InvalidType.AllLocal);
			_patient=new Patient { LName="Alder",FName="Pat",PatStatus=PatientStatus.Patient,PriProv=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			DataCore.NonQ("INSERT INTO patientnote (PatNum,OrthoMonthsTreatOverride) VALUES ("+POut.Long(_patient.PatNum)+",-1)");
			_patField=new PatField { PatNum=_patient.PatNum,FieldName="Retainer",FieldValue="Upper" };
			_patField.PatFieldNum=Crud.PatFieldCrud.Insert(_patField);
			AddRow(DateTime.Today.AddDays(-10),("Wire","16 SS"),("Elastics","Class II"));//entered before the earlier one
			AddRow(DateTime.Today.AddDays(-40),("Wire","14 NiTi"),("Hygiene","Good"));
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
			DataCore.NonQ("UPDATE patientnote SET UserNumOrthoLocked=0 WHERE PatNum="+POut.Long(_patient.PatNum));
		}
		#endregion The practice

		///<summary>The window as it is shown, but beside the screen: only then has it the panel that its notice covers. Returns the message boxes that came.</summary>
		private static List<string> InChart(Action<FormOrthoChart> action) {
			return WindowRig.Run(() => {
				using FormOrthoChart form=new FormOrthoChart(_patient.Copy()) { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-20000,-20000),ShowInTaskbar=false };
				form.Show();
				if(OrthoChartReads.IsOn()) {
					DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
					while(!WindowRig.Get<bool>(form,"_isFilled")) {
						if(DateTime.Now>dateTimeEnd) {
							Control notice=WindowRig.Get<Control>(WindowRig.Get<object>(form,"_readsNotice"),"_screenNoticePanel");
							Assert.Fail("The chart did not come: "+WindowRig.Get<ApiScreen<OrthoChartQuestion,OrthoChartData>>(form,"_apiScreen").State+"; "+notice.Text);
						}
						Pump(20);
					}
				}
				Pump(400);
				action(form);
			});
		}

		private static string GetWires(FormOrthoChart form) {
			return string.Join(",",WindowRig.Get<List<OrthoChartRow>>(form,"_listOrthoChartRows").Select(x => x.ListOrthoCharts.FirstOrDefault(y => y.FieldName=="Wire")?.FieldValue??"-"));
		}

		private static string GetLocked(FormOrthoChart form) => WindowRig.Get<Control>(form,"labelLocked").Text;

		///<summary>As typed into the first row.</summary>
		private static void TypeWire(FormOrthoChart form,string value) {
			WindowRig.Get<List<OrthoChartRow>>(form,"_listOrthoChartRows")[0].ListOrthoCharts.First(x => x.FieldName=="Wire").FieldValue=value;
			WindowRig.Set(form,"_hasChanged",true);
		}

		///<summary>Every text and button of the window, and the rows of its grids.</summary>
		private static List<string> Describe(FormOrthoChart form) {
			List<string> listLines=new List<string>();
			void Add(Control control) {
				if(control is ScreenNoticePanel) {
					Assert.IsFalse(control.Visible,control.Text);
					return;
				}
				if(control is GridOD grid) {
					listLines.AddRange(GetRows(grid).Select(x => grid.Name+" "+x));
					return;
				}
				if(control.Name!="") {
					listLines.Add(control.Name+"="+control.Text+(control.Enabled ? "" : " disabled"));
				}
				control.Controls.Cast<Control>().OrderBy(x => x.Name,StringComparer.Ordinal).ToList().ForEach(Add);
			}
			Add(form);
			return listLines;
		}

		///<summary>The rows by their time, whatever order they come in; and nothing is guessed when something is missing.</summary>
		[TestMethod]
		public void TheAnswer_IsReadWhole_OrRefused() {
			using Rig rig=new Rig(isApi:true);
			OrthoChartQuestion orthoChartQuestion=new OrthoChartQuestion(_patient.PatNum,hasOrtho:true);
			OrthoChartData orthoChartData=OrthoChartReads.Read(orthoChartQuestion)!;
			Assert.AreEqual("14 NiTi,16 SS",string.Join(",",orthoChartData.CopyRows().Select(x => x.ListOrthoCharts.First(y => y.FieldName=="Wire").FieldValue)));
			Assert.AreEqual(DateTime.Today.AddDays(-40),orthoChartData.CopyRows()[0].DateTimeService);
			Assert.AreEqual(0,orthoChartData.UserNumLocked);
			Assert.AreEqual("Upper",orthoChartData.PatFields.Single().FieldValue);
			Assert.AreEqual(24,orthoChartData.MonthsTotal);
			foreach(Action<JsonObject> action in new Action<JsonObject>[] { x => x.Remove("Rows"),x => x["Ortho"]=null,x => x["Lock"]!["Holder"]="Somebody",x => x["Patient"]!["PatStatus"]="Unknown",x => x["PatNum"]=987654 }) {
				JsonObject jsonObject=rig.Stored.Make();
				action(jsonObject);
				Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => new OrthoChartData(orthoChartQuestion,jsonObject)).Code);
			}
		}

		[TestMethod]
		public void AChartHeldByAnother_IsTheSame_OnBothTabs_WithOneQuestion() {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				DataCore.NonQ("UPDATE patientnote SET UserNumOrthoLocked="+POut.Long(USER_OTHER)+" WHERE PatNum="+POut.Long(_patient.PatNum));
				rig.Stored.Holder="User";
				rig.Stored.UserNum=USER_OTHER;
				InChart(form => {
					arrayLines[i]=Describe(form);
					WindowRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControl").SelectedIndex=1;
					arrayLines[i].AddRange(Describe(form).Select(x => "second tab: "+x));
				});
				if(i==1) {
					Assert.AreEqual("/patients/"+_patient.PatNum+"/OrthoChart?Parts=Ortho",rig.TakeAsked());
				}
			}
			CollectionAssert.AreEqual(arrayLines[0],arrayLines[1],"Database:\n"+string.Join("\n",arrayLines[0].Except(arrayLines[1]))+"\nAPI:\n"+string.Join("\n",arrayLines[1].Except(arrayLines[0])));
			Assert.AreEqual(2,arrayLines[1].Count(x => x.StartsWith("gridMain ")),string.Join("\n",arrayLines[1]));
			Assert.IsTrue(arrayLines[1].Any(x => x.StartsWith("gridPat ") && x.Contains("Upper")));
		}

		///<summary>The chart is asked for once; the lock and the day bring it with their answers.</summary>
		[TestMethod]
		public void AFreeChart_IsTaken_AndTheDayBegins_WithThreeCalls() {
			using Rig rig=new Rig(isApi:true);
			InChart(form => {
				Assert.AreEqual("/patients/"+_patient.PatNum+"/OrthoChart?Parts=Ortho\nPOST /patientnotes/"+_patient.PatNum+"/SetOrthoLock\nPOST /orthocharts/StartDay",rig.TakeAsked());
				Assert.AreEqual("Locked by: "+Security.CurUser.UserName,GetLocked(form));
				Assert.AreEqual("14 NiTi,16 SS,-",GetWires(form));
				Assert.AreEqual(3,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count,"Today's row is shown, though it is empty.");
			});
		}

		[TestMethod]
		public void WhoLooksOn_SeesEachChange_WhoWrites_KeepsWhatWasTyped() {
			using Rig rig=new Rig(isApi:true);
			rig.Stored.Holder="User";
			rig.Stored.UserNum=USER_OTHER;
			InChart(form => {
				rig.Stored.ListRows[0].ListOrthoCharts[0].FieldValue="18 SS";
				rig.Happens("orthochart.updated",_patient.PatNum);
				WaitUntil(() => GetWires(form)=="14 NiTi,18 SS","the change");
			});
			rig.Stored.Holder="Free";
			rig.Stored.UserNum=null;
			InChart(form => {
				TypeWire(form,"20 SS");
				rig.TakeAsked();
				rig.Stored.ListRows[0].ListOrthoCharts[0].FieldValue="19 SS";
				rig.Happens("orthochart.updated",_patient.PatNum);
				WaitUntil(() => rig.Kit!.Server.GetRequests().Count>0,"the question");
				Pump(400);
				Assert.AreEqual("20 SS,18 SS,-",GetWires(form));
			});
		}

		[TestMethod]
		public void AChartTakenByAnother_SavesWhatWasTyped_ThenLooksOn() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InChart(form => {
				TypeWire(form,"20 SS");
				rig.Stored.UserNum=USER_OTHER;
				rig.Happens("patientnote.updated",_patient.PatNum);
				WaitUntil(() => rig.BodySaved!=null,"the save");
				Pump(400);
				Assert.IsTrue((bool)rig.BodySaved!["TakenOver"]!);
				StringAssert.Contains(rig.BodySaved.ToJsonString(),"20 SS");
				Assert.IsFalse(WindowRig.Get<Control>(form,"butSave").Enabled);
				rig.Stored.ListRows[0].ListOrthoCharts[0].FieldValue="21 SS";
				rig.Happens("orthochart.updated",_patient.PatNum);
				WaitUntil(() => GetWires(form).Contains("21 SS"),"the other's change");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has taken control");
		}

		///<summary>ALT+S with the cell still being typed in: it was lost, and the window closed as if nothing had been changed.</summary>
		[TestMethod]
		public void TheCellTypedLast_IsSaved_WithAltS() {
			using Rig rig=new Rig(isApi:true);
			InChart(form => {
				GridOD gridMain=WindowRig.Get<GridOD>(form,"gridMain");
				int col=gridMain.Columns.ToList().FindIndex(x => (string)x.Tag=="Wire");
				WindowRig.PressAlt(WindowRig.TypeInCell(gridMain,col,0,"20 SS"),'s');
				WaitUntil(() => rig.BodySaved!=null,"the save");
				StringAssert.Contains(rig.BodySaved!.ToJsonString(),"20 SS");
			});
		}

		///<summary>Every save of the chart gets this answer: 503 when the server is away, 403 when it refuses.</summary>
		private static void AnswerSaves(Rig rig,int status) {
			Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit!.Server.FuncRaw;
			rig.Kit.Server.FuncRaw=x => x.Method=="GET" || !x.PathAndQuery.Contains("/orthocharts",StringComparison.Ordinal) ? funcRaw?.Invoke(x) : new FakeRawAnswer { Status=status,
				ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now\",\"status\":"+status+"}") };
		}

		private static void CloseByForce(FormOrthoChart form) {
			WindowRig.Set(form,"_orthoChartCloseKind",OrthoChartCloseKind.Forced);
			form.Close();
			Assert.IsFalse(form.Visible);
		}

		///<summary>TYPED-TEXT: the program logs off by itself and the save gets no answer, or is refused. A message stood on the screen, and the values went with the window. Now nothing stands there, and whoever
		///was signed in reads them at the next sign-in: what they changed and nothing else.</summary>
		[TestMethod]
		[DataRow(503)]
		[DataRow(403)]
		public void ValuesThatWereNotSaved_WaitForTheirUser_WhenTheProgramLogsOff(int status) {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			Userod userod=Security.CurUser;
			try {
				using Rig rig=new Rig(isApi:true);
				userod=Security.CurUser;
				List<string> listMessages=InChart(form => {
					TypeWire(form,"20 SS");
					AnswerSaves(rig,status);
					PatientNoteL.IsLogOffForced=true;
					CloseByForce(form);
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
				Assert.AreEqual(0,listTold.Count);
				Userod userodOther=userod.Copy();
				userodOther.UserNum=userod.UserNum+500;
				Security.CurUser=userodOther;
				PatientNoteL.TellWaiting();
				Assert.AreEqual(0,listTold.Count,"Nobody else's.");
				Security.CurUser=userod;
				PatientNoteL.TellWaiting();
				string text=listTold.Single();
				StringAssert.Contains(text,DateTime.Today.AddDays(-40).ToShortDateString()+", Wire: 20 SS");
				Assert.IsFalse(text.Contains("16 SS") || text.Contains("Hygiene"),"Not changed: "+text);
				Assert.AreEqual(status==503,text.Contains("may have been saved"),text);
				Assert.AreEqual(status==403,text.Contains("were not saved"),text);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
				Security.CurUser=userod;
			}
		}

		///<summary>A value still being typed is ended by the closing, and what that has to say (no permission for the row, a lost signature) stood on the screen. It waits as the values do.</summary>
		[TestMethod]
		public void WhatTheEndOfAnEditHasToSay_WaitsToo() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				using Rig rig=new Rig(isApi:true);
				List<string> listMessages=InChart(form => {
					void Say(string text) => form.GetType().GetMethod("SayOrKeep",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,new object[] { text });
					Say("Said at once.");
					PatientNoteL.IsLogOffForced=true;
					Say("Said later.");
				});
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"Said at once.");
				Assert.AreEqual(0,listTold.Count);
				PatientNoteL.TellWaiting();
				StringAssert.Contains(listTold.Single(),"Said later.");
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		[TestMethod]
		public void WithNothingChanged_TheProgramsLogOff_KeepsNothing() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				using Rig rig=new Rig(isApi:true);
				List<string> listMessages=InChart(form => {
					AnswerSaves(rig,503);
					PatientNoteL.IsLogOffForced=true;
					CloseByForce(form);
				});
				PatientNoteL.TellWaiting();
				Assert.AreEqual(0,listMessages.Count+listTold.Count,string.Join(" | ",listMessages.Concat(listTold)));
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		[TestMethod]
		public void AChartTakenByAnother_WithTheServerAway_ShowsWhatWasTyped_Once() {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				using Rig rig=new Rig(isApi:true);
				List<string> listMessages=InChart(form => {
					TypeWire(form,"20 SS");
					AnswerSaves(rig,503);
					rig.Stored.UserNum=USER_OTHER;
					rig.Happens("patientnote.updated",_patient.PatNum);
					WaitUntil(() => listTold.Count>0,"the values");
					CloseByForce(form);
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listTold.Single(),"Another user just took control.");
				StringAssert.Contains(listTold[0],"Wire: 20 SS");
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
			}
		}

		[TestMethod]
		public void APatientWhoIsMerged_ClosesTheChart() {
			using Rig rig=new Rig(isApi:true);
			rig.Stored.Holder="User";
			rig.Stored.UserNum=USER_OTHER;
			List<string> listMessages=InChart(form => {
				rig.Stored.PatStatus="Archived";
				rig.Stored.IsMerged=true;
				rig.Happens("patient.updated",_patient.PatNum);
				WaitUntil(() => WindowRig.Get<bool>(form,"_isClosingForPatientGone"),"the closing");
				Pump(200);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"This patient was merged");
		}
	}
}
