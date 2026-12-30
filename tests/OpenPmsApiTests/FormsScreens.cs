// READS-FORMS (docs/port-notes/READS-FORMS.md, "The measure"): Patient Forms and a sheet for the budget (ReadBudgets.tsv): the whole way from the question to what the windows draw. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class FormsScreens {
		private static readonly ConditionalWeakTable<ReadRig,Forms> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Forms>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Patient Forms opens",x => Of(x).ShowList(),x => Of(x).ReadListDirect()) { Prepare=x => Of(x) };
			yield return new ReadScreen("A sheet opens",x => Of(x).ShowSheet(),x => Of(x).ReadSheetDirect()) { Prepare=x => Of(x) };
		}

		private static Forms Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => new Forms(x));
		}

		///<summary>A patient with 40 sheets, each with 120 fields; where times are taken they are in a scratch database behind the rig's relay too.</summary>
		private sealed class Forms {
			private const int COUNT_SHEETS=40;
			private const int COUNT_FIELDS=120;
			private readonly long _patNum=10;
			private readonly List<B.Sheet> _listSheets=new List<B.Sheet>();

			public Forms(ReadRig readRig) {
				DateTime dateTime=new DateTime(2026,3,4,9,30,0);
				for(int i=0;i<COUNT_SHEETS;i++) {
					B.Sheet sheet=new B.Sheet { SheetNum=i+1,SheetType=i%2==0 ? B.SheetTypeEnum.PatientForm : B.SheetTypeEnum.MedicalHistory,PatNum=_patNum,Description="Sample form "+i,DateTimeSheet=dateTime.AddDays(-i),
						DateTSheetEdited=dateTime.AddDays(-i),FontName="Segoe UI",FontSize=9,Width=850,Height=1100,InternalNote="" };
					sheet.SheetFields=Enumerable.Range(1,COUNT_FIELDS).Select(x => new B.SheetField { SheetFieldNum=i*COUNT_FIELDS+x,SheetNum=sheet.SheetNum,FieldType=B.SheetFieldType.InputField,FieldName="misc",
						FieldValue="Sample answer "+x,FontName="Segoe UI",FontSize=9,XPos=20+x%4*200,YPos=20+x/4*30,Width=180,Height=20 }).ToList();
					_listSheets.Add(sheet);
				}
				if(readRig.Database!="") {
					if(!B.Prefs.DictIsNull()) {
						B.Prefs.ClearCache();
					}
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					_patNum=B.Crud.PatientCrud.Insert(new B.Patient { LName="Sample",FName="Alex",PatStatus=B.PatientStatus.Patient });
					foreach(B.Sheet sheet in _listSheets) {
						sheet.PatNum=_patNum;
						sheet.SheetNum=B.Crud.SheetCrud.Insert(sheet);
						foreach(B.SheetField sheetField in sheet.SheetFields) {
							sheetField.SheetNum=sheet.SheetNum;
							sheetField.SheetFieldNum=B.Crud.SheetFieldCrud.Insert(sheetField);
						}
					}
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				B.Api.Rows.ApiRows.FuncGetSessionOverride=() => readRig.Session;
				ListsPractice listsPractice=new ListsPractice(readRig.Server);
				string list=new JsonObject { ["PatNum"]=_patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patNum) },["Forms"]=ScreenPractice.ToArray(_listSheets.Select(x => new JsonObject {
					["SheetNum"]=x.SheetNum,["SheetType"]=x.SheetType.ToString(),["DateTime"]=PracticeClock.ToApiText(x.DateTimeSheet),["DateTEdited"]=PracticeClock.ToApiText(x.DateTSheetEdited),
					["Description"]=x.Description,["ShowInTerminal"]=0,["DateTimeSubmitted"]=null })) }.ToJsonString();
				listsPractice.DictLists["/api/v1/patients/"+_patNum+"/Forms"]=_ => JsonNode.Parse(list)!.AsObject();
				string whole=new JsonObject { ["Sheet"]=FormsKit.ToJson(_listSheets[0]),["Signatures"]=new JsonArray(),["Fields"]=ScreenPractice.ToArray(_listSheets[0].SheetFields.Select(x => FormsKit.ToJson(x))) }
					.ToJsonString();
				listsPractice.DictLists["/api/v1/sheets/"+_listSheets[0].SheetNum+"/Whole"]=_ => JsonNode.Parse(whole)!.AsObject();
				readRig.ListAtEnd.Add(() => {
					PracticeClock.FuncGetPracticeTimeOverride=null;
					B.Api.Rows.ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					if(!B.Prefs.DictIsNull()) {
						B.Prefs.ClearCache();
					}
				});
			}

			public void ShowList() {
				PatientFormsData patientFormsData=PatientFormsReads.Read(SetupListCalls.Send<JsonObject>(PatientFormsReads.Ask(_patNum).MakeCall()).Value!);
				Assert.AreEqual(COUNT_SHEETS,patientFormsData.TableForms.Rows.Count);
			}

			public void ReadListDirect() {
				B.Patients.GetPat(_patNum);
				Assert.AreEqual(COUNT_SHEETS,B.PatientFormsList.GetTable(_patNum).Rows.Count);
				B.FormSubmittedDates.GetForPatient(_patNum);
			}

			public void ShowSheet() {
				Assert.AreEqual(COUNT_FIELDS,FormReads.GetSheet(_listSheets[0].SheetNum)!.SheetFields.Count);
			}

			public void ReadSheetDirect() {
				Assert.AreEqual(COUNT_FIELDS,B.Sheets.GetSheet(_listSheets[0].SheetNum).SheetFields.Count);
			}
		}
	}
}
