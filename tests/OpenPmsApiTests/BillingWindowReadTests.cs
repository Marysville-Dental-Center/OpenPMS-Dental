// READS-BILLING (docs/port-notes/READS-BILLING.md): the window of a repeating charge, the Statement window and a payment that a list opens, from a scratch database and through the stand-in of the OpenPMS
// API over the same rows: the same texts and picture, and no question to the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class BillingWindowReadTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		///<summary>Heads the super family, in a family of their own.</summary>
		private static B.Patient _patientSuperHead=null!;
		private static B.Patient _patientGuarantor=null!;
		private static B.Patient _patient=null!;
		private static B.RepeatCharge _repeatChargeOver=null!;
		private static B.RepeatCharge _repeatChargeActive=null!;
		private static B.Statement _statement=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsBillingWindows").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			B.Prefs.UpdateBoolNoCache(B.PrefName.ShowFeatureSuperfamilies,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.BillingUseBillingCycleDay,true);
			_patientSuperHead=AddPatient("Hanna",0,0,1);
			_patientSuperHead.SuperFamily=_patientSuperHead.PatNum;
			Crud.PatientCrud.Update(_patientSuperHead);
			_patientGuarantor=AddPatient("Anna",0,_patientSuperHead.PatNum,17);
			_patient=AddPatient("Ben",_patientGuarantor.PatNum,_patientSuperHead.PatNum,12);
			_repeatChargeOver=AddRepeatCharge(DateTime.Today.AddYears(-2),DateTime.Today.AddYears(-1));
			_repeatChargeActive=AddRepeatCharge(DateTime.Today.AddYears(-1),DateTime.MinValue);
			_statement=new B.Statement { PatNum=_patientGuarantor.PatNum,DateSent=DateTime.Today,DateRangeFrom=new DateTime(2026,1,1),DateRangeTo=new DateTime(2200,1,1),Note="Thank you",NoteBold="",
				Mode_=B.StatementMode.Mail,Intermingled=true,SuperFamily=_patientSuperHead.PatNum,StatementType=B.StmtType.NotSet };
			_statement.StatementNum=Crud.StatementCrud.Insert(_statement);
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
			ApiStatements.FuncGetSessionOverride=() => ApiRows.FuncGetSessionOverride!();//the kit's
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiStatements.FuncGetSessionOverride=null;
		}

		private static B.Patient AddPatient(string fName,long guarantor,long superFamily,int billingCycleDay) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,PatStatus=B.PatientStatus.Patient,PriProv=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,HasSuperBilling=true,
				SuperFamily=superFamily,BillingCycleDay=billingCycleDay,BillingType=B.Defs.GetDefsForCategory(B.DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private static B.RepeatCharge AddRepeatCharge(DateTime dateStart,DateTime dateStop) {
			B.RepeatCharge repeatCharge=new B.RepeatCharge { PatNum=_patient.PatNum,ProcCode=B.ProcedureCodes.GetWhere(x => x.Descript!="").First().ProcCode,ChargeAmt=42.5,DateStart=dateStart,DateStop=dateStop,
				Note="Sample note",IsEnabled=true };
			repeatCharge.RepeatChargeNum=Crud.RepeatChargeCrud.Insert(repeatCharge);
			return repeatCharge;
		}
		#endregion The practice

		#region The stand-in
		///<summary>getStatementEdit, and the rows of patients one by one, as the database had them.</summary>
		private sealed class BillingPractice:ScreenPractice {
			private readonly List<B.Patient> _listPatients;

			public BillingPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
				_listPatients=Crud.PatientCrud.SelectMany("SELECT * FROM patient ORDER BY PatNum");
			}

			protected override bool IsOfScreen(string path) {
				return path.StartsWith("/api/v1/statements/",StringComparison.Ordinal) || path.StartsWith("/api/v1/patients/",StringComparison.Ordinal);
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				string[] arrayParts=path.Split('/');
				if(arrayParts[3]=="patients") {
					B.Patient? patient=_listPatients.Find(x => x.PatNum.ToString()==arrayParts[4]);
					return patient==null ? null : ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),patient);
				}
				if(arrayParts[4]!=_statement.StatementNum.ToString()) {
					return null;
				}
				if(arrayParts[5]=="EmailPreview") {
					return new JsonObject { ["StatementNum"]=_statement.StatementNum,["PatNum"]=_statement.PatNum,["AttachmentName"]="Statement_Sampleton.pdf",["BodyText"]="Sample text",["EmailAddressNum"]=null,
						["FromAddress"]="frontdesk@example.com",["HtmlType"]="Regular",["IsSenderReady"]=true,["Subject"]="Your statement",["ToAddress"]="anna@example.com" };
				}
				B.Patient patientStatement=_listPatients.Find(x => x.PatNum==_statement.PatNum)!;
				B.Patient patientGuarantor=_listPatients.Find(x => x.PatNum==patientStatement.Guarantor)!;
				JsonObject? toHead(B.Patient? patient) => patient==null ? null : new JsonObject { ["PatNum"]=patient.PatNum,["SuperFamily"]=patient.SuperFamily,["HasSuperBilling"]=patient.HasSuperBilling };
				return new JsonObject {
					["Statement"]=new JsonObject { ["StatementNum"]=_statement.StatementNum,["PatNum"]=_statement.PatNum,["ETag"]="\"s1\"",["DateSent"]=_statement.DateSent.ToString("yyyy-MM-dd"),["DateRangeFrom"]="2026-01-01",
						["DateRangeTo"]=null,["Note"]=_statement.Note,["Mode_"]="Mail",["IsSent"]=false,["SuperFamily"]=_statement.SuperFamily,["DocNum"]=null,["StatementType"]="NotSet" },
					["Patient"]=new JsonObject { ["PatNum"]=patientStatement.PatNum,["LName"]=patientStatement.LName,["FName"]=patientStatement.FName,["MiddleI"]="",["Preferred"]="",["Salutation"]="",["Email"]="",
						["ClinicNum"]=null,["PriProv"]=patientStatement.PriProv,["BillingType"]=patientStatement.BillingType,["Guarantor"]=patientStatement.Guarantor },
					["Guarantor"]=toHead(patientGuarantor),["SuperHead"]=toHead(_listPatients.Find(x => x.PatNum==patientGuarantor.SuperFamily)),["Document"]=null,
					["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patientStatement.PatNum) } };
			}
		}

		private sealed class Rig:ClaimWindowRig {
			public Rig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => new BillingPractice(x));
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Statements || x==ApiArea.Ledger;
				}
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Statements;//as in the program, where the statements are always the API's
				SignIn();
			}

			///<summary>Shows the window. Returns what it asked the database meanwhile.</summary>
			public List<string> Show(Form form) {
				return Listen(() => {
					ShowAway(form);
					Pump(100);
				});
			}
		}
		#endregion The stand-in

		private static void AssertSame(Func<bool,Form> funcMake,string what,string[] arrayCalls,params string[] arrayTexts) {
			List<(string text,Bitmap bitmap)> listShown=new List<(string,Bitmap)>();
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				List<string> listCommands=rig.Show(funcMake(isApi));
				if(isApi) {
					Assert.AreEqual("",string.Join("\n",listCommands),what);
					Assert.AreEqual(string.Join(" | ",arrayCalls),string.Join(" | ",rig.TakeCalls()),what);
				}
				rig.Draw().Dispose();//the first picture of a process can differ from its own second one
				listShown.Add((rig.GetText(),rig.Draw()));
			}
			Assert.AreEqual(listShown[0].text,listShown[1].text,what);
			Assert.AreEqual("",ClaimWindowRig.Compare(listShown[0].bitmap,listShown[1].bitmap),what);
			foreach(string text in arrayTexts) {
				StringAssert.Contains(listShown[1].text,text,what);
			}
			listShown.ForEach(x => x.bitmap.Dispose());
		}

		///<summary>The patient and their charges are the Account's: nothing is asked.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ARepeatingCharge_TakesWhatTheAccountHas() {
			WindowRig.Run(() => {
				Form make(bool isApi) => new FormRepeatChargeEdit(_repeatChargeActive.Copy()) { PatientOfAccount=isApi ? _patient : null,
					ListRepeatChargesOfAccount=isApi ? new[] { _repeatChargeOver,_repeatChargeActive } : new B.RepeatCharge[0] };
				AssertSame(make,"a charge",new string[0],"textBillingDay: 12","textChargeAmt: 42.50");
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					foreach((B.RepeatCharge[] arrayCharges,bool isActive) in new[] { (new[] { _repeatChargeOver,_repeatChargeActive },true),(new[] { _repeatChargeOver },false) }) {
						if(!isApi && !isActive) {
							continue;//the database has both
						}
						using FormRepeatChargeEdit formRepeatChargeEdit=new FormRepeatChargeEdit(new B.RepeatCharge { PatNum=_patient.PatNum }) { PatientOfAccount=isApi ? _patient : null,ListRepeatChargesOfAccount=arrayCharges };
						Assert.AreEqual(isActive,(bool)typeof(FormRepeatChargeEdit).GetMethod("HasActiveCharge",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formRepeatChargeEdit,null)!);
					}
				}
			});
		}

		///<summary>A stored one brings who heads the family and the super family in one answer. For one that is not stored yet the family is the Account's, and only a head from another family is read.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AStatement_BringsItsHeads() {
			List<string> listMessages=WindowRig.Run(() => {
				AssertSame(_ => new FormStatementOptions { StatementCur=_statement.Copy() },"stored",new[] { "GET /statements/"+_statement.StatementNum+"/Edit" },"checkSuperStatement: Send to super family True");
				B.Family family=new B.Family(new List<B.Patient> { _patientGuarantor,_patient });
				B.Statement makeNew() => new B.Statement { PatNum=_patientGuarantor.PatNum,DateSent=DateTime.Today,DateRangeTo=new DateTime(2200,1,1),Note="",NoteBold="",IsNew=true };
				AssertSame(isApi => new FormStatementOptions { StatementCur=makeNew(),FamilyOfAccount=isApi ? family : null },"new",new[] { "GET /patients/"+_patientSuperHead.PatNum });
				B.Family familyOfHead=new B.Family(new List<B.Patient> { _patientSuperHead });
				AssertSame(isApi => new FormStatementOptions { StatementCur=new B.Statement { PatNum=_patientSuperHead.PatNum,DateSent=DateTime.Today,DateRangeTo=new DateTime(2200,1,1),Note="",NoteBold="",IsNew=true },
					FamilyOfAccount=isApi ? familyOfHead : null },"new, of the head",new string[0]);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
		}

		///<summary>The check mark went, and with it the super family's balances when the statement was saved again, only because the answer had not come.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AStatementOfASuperFamily_StaysOne_WhenItsHeadsCannotBeRead() {
			bool isChecked=false;
			long patNumHead=0;
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit!.Server.FuncRaw;
				rig.Kit.Server.FuncRaw=x => x.PathAndQuery.StartsWith("/api/v1/statements/",StringComparison.Ordinal)
					? new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") } : funcRaw?.Invoke(x);
				using FormStatementOptions formStatementOptions=new FormStatementOptions { StatementCur=_statement.Copy() };
				rig.Show(formStatementOptions);
				isChecked=WindowRig.Get<OpenPmsDental.UI.CheckBox>(formStatementOptions,"checkSuperStatement").Checked;
				patNumHead=WindowRig.Get<B.Patient>(formStatementOptions,"_patientSuperHead").PatNum;
			});
			Assert.IsTrue(listMessages.Count>0,"It is said.");
			Assert.IsTrue(isChecked);
			Assert.AreEqual(_statement.SuperFamily,patNumHead);
		}

		///<summary>Neither the text of the e-mail nor the CSV file asks the database anything. Without an answer it is said, and there is no file and no e-mail.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheEmailAndTheCsvFile_ComeFromTheApi() {
			string pathCsv="/api/v1/workflow/statements/"+_statement.StatementNum+"/csv?ExcludeTransfers=true";
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				List<string> listFiled=new List<string>();
				Func<RecordedRequest,FakeRawAnswer?> funcRaw=rig.Kit!.Server.FuncRaw!;
				bool isRefused=false;
				rig.Kit.Server.FuncRaw=recordedRequest => {
					switch(recordedRequest.Method+" "+recordedRequest.PathAndQuery.Split('?')[0]) {
						case "GET /api/v1/documents/Store":
							return Json(new JsonObject { ["Kind"]="Folder",["AcceptsFiles"]=true,["MaxFileBytes"]=10000 });
						case "POST /api/v1/documents/Files":
							listFiled.Add("file");
							return Json(new JsonObject { ["PatNum"]=_statement.PatNum,["Folder"]="S/Sample",["FileName"]="File_1.csv",["Path"]="S/Sample/File_1.csv",["FileKey"]=Guid.NewGuid().ToString(),["Size"]=3,
								["Sha256"]=new string('0',64) });
						case "POST /api/v1/documents":
							listFiled.Add((string)JsonNode.Parse(recordedRequest.Body)!["Description"]!);
							return Json(ApiRowValues.ToJson(FormTables.Get<B.Document>(),new B.Document { DocNum=81,PatNum=_statement.PatNum }));
					}
					if(recordedRequest.PathAndQuery==pathCsv && !isRefused) {
						return new FakeRawAnswer { ContentType="text/csv",Body=new byte[] { 65,66,67 } };
					}
					return isRefused ? new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") } : funcRaw(recordedRequest);
				};
				using FormStatementOptions formStatementOptions=new FormStatementOptions { StatementCur=_statement.Copy() };
				rig.Show(formStatementOptions);
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(formStatementOptions,"checkExcludeTxfr").Checked=true;
				B.EmailMessage? emailMessage=null;
				byte[]? csv=null;
				List<string> listAsked=ClaimWindowRig.Listen(() => {
					emailMessage=(B.EmailMessage?)Call(formStatementOptions,"ReadEmailMessage");
					csv=(byte[]?)Call(formStatementOptions,"ExportCsvThroughApi");
				});
				Assert.AreEqual("",string.Join("\n",listAsked));
				Assert.AreEqual("Your statement Sample text",emailMessage!.Subject+" "+emailMessage.BodyText);
				CollectionAssert.AreEqual(new byte[] { 65,66,67 },csv);
				Assert.AreEqual("file, SampletonAnna0.csv",string.Join(", ",listFiled));
				isRefused=true;
				listFiled.Clear();
				Assert.IsNull(Call(formStatementOptions,"ReadEmailMessage"));
				Assert.IsNull(Call(formStatementOptions,"ExportCsvThroughApi"));
				Assert.AreEqual(0,listFiled.Count);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[1],"The CSV file was not saved.");
		}

		///<summary>The Account's E-mail Statement: the document and the text of the API, and nothing of the images folder or the database.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheEmailOfTheAccount_HasTheApisDocument() {
			string pathPdf="/api/v1/workflow/statements/"+_statement.StatementNum+"/pdf";
			byte[] pdf=System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 sample");
			B.Pref pref=B.Prefs.GetOne(B.PrefName.AtoZfolderUsed);
			string pathFile="";
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				B.Prefs.UpdateValueForKey(new B.Pref { PrefNum=pref.PrefNum,PrefName=pref.PrefName,ValueString=((int)B.DataStorageType.InDatabase).ToString() });//the attachments then go into the temporary folder
				try {
					string folder=B.EmailAttaches.GetAttachPath();
					Directory.CreateDirectory(folder);
					Func<RecordedRequest,FakeRawAnswer?> funcRaw=rig.Kit!.Server.FuncRaw!;
					bool isRefused=false;
					rig.Kit.Server.FuncRaw=recordedRequest => {
						if(recordedRequest.PathAndQuery.Split('?')[0]!=pathPdf) {
							return funcRaw(recordedRequest);
						}
						return isRefused ? new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") }
							: new FakeRawAnswer { ContentType="application/pdf",Body=pdf };
					};
					B.EmailMessage? emailMessage=null;
					List<string> listAsked=ClaimWindowRig.Listen(() => emailMessage=StatementEmailL.Make(null,_statement.StatementNum,_patient,isExcludeTransfers:false));
					Assert.AreEqual("",string.Join("\n",listAsked));
					Assert.AreEqual("Your statement Sample text",emailMessage!.Subject+" "+emailMessage.BodyText);
					B.EmailAttach emailAttach=emailMessage.Attachments.Single();
					Assert.AreEqual(B.Statements.GetEmailPdfDisplayName(_patient),emailAttach.DisplayedFileName);
					pathFile=Path.Combine(folder,emailAttach.ActualFileName);
					CollectionAssert.AreEqual(pdf,File.ReadAllBytes(pathFile));
					isRefused=true;
					Assert.IsNull(StatementEmailL.Make(null,_statement.StatementNum,_patient,isExcludeTransfers:false));
				}
				finally {
					B.Prefs.UpdateValueForKey(pref);
					if(pathFile!="") {
						File.Delete(pathFile);
					}
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>From a list that is older than its deletion.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APaymentThatIsGone_IsSaid() {
			foreach(bool isApi in new[] { false,true }) {
				bool isOpened=true;
				List<string> listMessages=WindowRig.Run(() => {
					using Rig rig=new Rig(isApi);
					using Form form=new Form();
					isOpened=PortalPaymentL.OpenPayment(form,987654);
				});
				Assert.IsFalse(isOpened);
				StringAssert.Contains(listMessages.Single(),"This payment no longer exists.");
			}
		}
		private static FakeRawAnswer Json(JsonObject jsonObject) {
			return new FakeRawAnswer { Body=System.Text.Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
		}

		private static object? Call(Form form,string method) {
			return form.GetType().GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null);
		}
	}
}
