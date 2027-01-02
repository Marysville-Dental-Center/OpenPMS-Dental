// Built-in sheets filled by the trial's real OpenPMS API, as the program prints them: prescriptions, labels, a slip and a letter (docs/specs/sheet-fit.md). Synthetic data only, and only what is made here is deleted again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using UnitTestsCore;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;

namespace ApiTrialTests {
	///<summary>Runs when OPMS_TRIAL_SHEETS names a folder for the pictures, and then alone in its process: it connects the program itself, and turns the program's log on.</summary>
	[TestClass]
	public class BuiltInSheetsRealServerTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly Type _typeJob=typeof(FormOpenDental).Assembly.GetType("OpenPmsDental.SheetPrintingJob",true)!;
		private static readonly string _folder=Environment.GetEnvironmentVariable("OPMS_TRIAL_SHEETS")??"";
		private static readonly string[] _arraySigs3={ "Take one tablet by mouth every six hours with food as needed for pain. Do not take more than four tablets in one day. Do not drive while you take it. Call us at once if you get a rash or if it does not help. END-ONE" };
		private static readonly string[] _arraySigs4={
			"Take one tablet by mouth every six hours with food as needed for pain. Do not take more than four tablets in one day. Do not drive or work on ladders while you take it. Call us at once if you get a rash, or if the pain does not get better soon. END-ONE",
			"Take two capsules by mouth now, then one capsule three times a day until all are gone, also when you feel better. Drink a full glass of water with each. Call us at once if you get a rash or a fever. Keep them away from children and from pets. END-TWO" };
		private static bool _isConnected;
		private readonly List<string> _listReport=new List<string>();
		private readonly List<string> _listCut=new List<string>();
		private int _countVoid;

		private static void Connect() {
			if(_isConnected) {
				return;
			}
			TrialSettings trialSettings=TrialSettings.ReadFromVariable()!;
			TrialDatabaseAddress address=trialSettings.DatabaseRouted;
			TrialGuard.CheckDatabase(address);
			TrialCulture.Set();
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			new DataConnection().SetDb(address.Host+":"+address.Port.ToString(CultureInfo.InvariantCulture),address.Name,address.User,address.Password,"","",DatabaseType.MySql,true,
				address.Port==DevDbTls.PORT ? DevDbTls.GetSslCa(address.Host) : "");
			Security.CurComputerName="SHEETS-TRIAL";
			PdfSharpSetup.Init();
			RoutedConnection.Connect(trialSettings,ApiRouting.AreasOfRelease.Where(x => x!=ApiArea.Email).ToArray());
			Userod userod=null!;
			RoutedConnection.Arrange(() => userod=Userods.GetUserByName(TrialUser.Administrator,false));
			Security.CurUser=userod;
			Clinics.SetClinicNum(0);
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Password);
			ApiConnection.GetSession();
			_isConnected=true;
		}

		private void Say(string text) => _listReport.Add(text);

		private static string Describe(SheetField x) => x.FieldName+" x"+x.XPos+" y"+x.YPos+" "+x.Width+"x"+x.Height+" "+x.FontSize.ToString(CultureInfo.InvariantCulture)+"pt "+x.GrowthBehavior;

		private Sheet Fill(Patient patient,List<RxPat> listRxPats,bool isSaidRaw) {
			Sheet sheet;
			if(listRxPats.Count==1) {//FormRxEdit.PrintRx
				sheet=SheetUtil.CreateSheet(SheetDefs.GetSheetsDefault(SheetTypeEnum.Rx,Clinics.ClinicNum),patient.PatNum);
				SheetParameter.SetParameter(sheet,"RxNum",listRxPats[0].RxNum);
			}
			else {//SheetPrintingJob.PrintMultiRx
				SheetDef sheetDef=SheetDefs.GetInternalOrCustom(SheetInternalType.RxMulti);
				if(sheetDef.Parameters.Count==0) {
					sheetDef.Parameters.Add(new SheetParameter(true,"ListRxNums"));
					sheetDef.Parameters.Add(new SheetParameter(true,"ListRxSheet"));
				}
				sheet=SheetUtil.CreateSheet(sheetDef,patient.PatNum);
				SheetParameter.SetParameter(sheet,"ListRxNums",listRxPats);
				SheetParameter.SetParameter(sheet,"ListRxSheet",new List<int> { 1,2,3,4 });
			}
			Assert.AreEqual(0L,sheet.SheetDefNum,"Not a built-in layout.");
			if(isSaidRaw) {//the server's own answer, before the program touches it
				JsonObject answer=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.FillSheet) { Body=FormFills.MakeQuestion(sheet) }).Value!;
				JsonArray arrayFields=(JsonArray)answer["Fields"]!;
				Say("The server sent "+arrayFields.Count+" fields; its directions: "+string.Join("; ",arrayFields.Where(x => ((string?)x!["FieldName"]??"").StartsWith("Sig",StringComparison.Ordinal))
					.Select(x => x!["FieldName"]+" x"+x["XPos"]+" y"+x["YPos"]+" "+x["Width"]+"x"+x["Height"]+" "+x["FontSize"]+"pt, "+((string?)x["FieldValue"]??"").Length+" characters")));
			}
			Assert.IsTrue(ImageFiles.IsOn && FormFills.IsOfApi(sheet.SheetType),"Not filled through the API.");
			Assert.IsTrue(FormOpenL.TryFill(sheet),"Not filled.");
			listRxPats.ForEach(x => Assert.AreEqual(1,sheet.SheetFields.Count(y => y.FieldValue==x.Sig),"The directions are not on the sheet as written."));
			return sheet;
		}

		///<summary>As RxOnePaperDbTests.Print: PrintBatch's layout and the page event, onto pictures in place of a printer. 0: refused.</summary>
		private static int Print(Sheet sheet,string path) {
			object job=Activator.CreateInstance(_typeJob,nonPublic:true)!;
			_typeJob.GetField("_listSheets",FLAGS)!.SetValue(job,new List<Sheet> { sheet });
			SheetTextFit.LayOut(sheet,isPdf:false,() => SheetUtil.CalculateHeights(sheet,null,null,false,40,60,isPrintingOnly:true));
			if(!SheetTextCutL.MayGoOnLaidOut(new[] { sheet },isPdf:false,isSilent:true)) {
				return 0;
			}
			const int dpi=600;
			for(int count=1;count<9;count++) {
				using Bitmap bitmap=new Bitmap(sheet.WidthPage*dpi/100,sheet.HeightPage*dpi/100,PixelFormat.Format24bppRgb);
				bitmap.SetResolution(dpi,dpi);
				Graphics g=Graphics.FromImage(bitmap);
				g.Clear(Color.White);
				g.PageUnit=GraphicsUnit.Inch;
				g.PageScale=0.01f;
				Rectangle rectangle=new Rectangle(0,0,sheet.WidthPage,sheet.HeightPage);
				PrintPageEventArgs e=new PrintPageEventArgs(g,rectangle,rectangle,new PageSettings());
				_typeJob.GetMethod("pd_PrintPage",FLAGS)!.Invoke(job,new object?[] { null,e });
				bitmap.Save(path+"-paper"+count+".png",ImageFormat.Png);
				if(!e.HasMorePages) {
					return count;
				}
			}
			return 9;
		}

		private void SayPlaces(string what,Sheet sheet,bool isPdf) {
			_countVoid=sheet.SheetFields.Count(x => x.FieldValue=="VOID");
			if(!isPdf) {//after a PDF the sheet has its own sizes again
				_listCut.AddRange(SheetTextFit.FindCut(sheet,isPdf).Select(x => x.FieldName));
			}
			Say(what+": cut: ["+string.Join(", ",SheetTextFit.FindCut(sheet,isPdf).Select(x => x.FieldName))+"]; VOID "+sheet.SheetFields.Count(x => x.FieldValue=="VOID"));
			foreach(SheetField field in sheet.SheetFields.Where(x => x.FieldValue!="" && new[] { "Drug","Sig","clinic.address","pat.address","clinic.cityStateZip","pat.cityStateZip" }.Contains((x.FieldName??"").TrimEnd('2','3','4')))
				.OrderBy(x => x.YPos).ThenBy(x => x.XPos)) {
				Say("   "+Describe(field)+"  \""+field.FieldValue.Replace("\r\n"," / ")+"\"");
			}
			foreach(SheetField field in sheet.SheetFields.Where(x => x.FieldValue=="Signature of Prescriber" || (x.FieldType==SheetFieldType.Line && x.Width==230))) {
				Say("   "+field.FieldType+" "+field.FieldValue+" x"+field.XPos+" y"+field.YPos);
			}
		}

		[TestMethod]
		[DataRow(1)]
		[DataRow(2)]
		[DataRow(3)]
		public void Papers(int number) {
			if(_folder=="") {
				Assert.Inconclusive("API trial, built-in sheets: NOT RUN. OPMS_TRIAL_SHEETS names no folder.");
			}
			Directory.CreateDirectory(_folder);
			string path=Path.Combine(_folder,"prescriptions-"+number);
			Connect();
			Logger.CloseLogger();
			Logger.LoggerDirOverride=Path.Combine(_folder,"log-"+number+"-"+DateTime.Now.ToString("HHmmss",CultureInfo.InvariantCulture));
			string log="";
			long patNum=0,clinicNum=0;
			List<RxPat> listRxPats=new List<RxPat>();
			try {
				SystemCapabilities systemCapabilities=ApiConnection.GetCapabilitiesOpening()!;
				Say("Server: "+systemCapabilities.Implementation+" "+systemCapabilities.Version+", API "+systemCapabilities.ApiVersion);
				Say("Program: "+typeof(Sheet).Assembly.GetName().Version+", "+typeof(Sheet).Assembly.Location);
				Patient patient=null!;
				string address=number==3 ? "12345 North Sample Boulevard Extension, Building 12" : "12345 Sample Road";
				string address2=number==3 ? "Apartment 3456, care of Sampletown Family Services" : "";
				RoutedConnection.Arrange(() => {
					Clinic clinic=new Clinic { Description="Sheets Trial",Abbr="SHTRIAL",Address=address,Address2=address2,City="Sampletown",State="WA",Zip="98000",Phone="5555550123" };
					clinicNum=Clinics.Insert(clinic);
					patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane",clinicNum:clinicNum,priProvNum:1);
					patNum=patient.PatNum;
					Patient patientOld=patient.Copy();
					(patient.Address,patient.Address2,patient.City,patient.State,patient.Zip,patient.Birthdate)=(address,address2,"Sampletown","WA","98000",new DateTime(1980,1,1));
					Patients.Update(patient,patientOld);
					string[] arraySigs=number==1 ? _arraySigs3 : _arraySigs4;
					for(int i=0;i<arraySigs.Length;i++) {
						RxPat rxPat=new RxPat { PatNum=patNum,ProvNum=1,ClinicNum=clinicNum,Drug="Synthetic"+(i+1)+" 500 mg tab",Sig=arraySigs[i],Disp="20",Refills="0",RxDate=new DateTime(2027,1,1),DaysOfSupply=10 };
						RxPats.Insert(rxPat);
						listRxPats.Add(rxPat);
					}
				});
				ODBuild.IsUnitTest=false;//else the program's log writes nothing
				Logger.WriteLine("CONTROL LINE of the trial: the log is written.","Sheets");
				int papers=-1,pages=-1;
				string refused="";
				List<string> listBoxes=WindowRig.Run(() => {
					Sheet sheet=Fill(patient,listRxPats,isSaidRaw:true);
					Say("After the program took it: "+string.Join("; ",sheet.SheetFields.Where(x => (x.FieldName??"").StartsWith("Sig",StringComparison.Ordinal)).Select(Describe)));
					if(listRxPats.Count==1) {
						SheetUtil.CalculateHeights(sheet);
					}
					papers=Print(sheet,path);
					SayPlaces("Paper, "+papers+" sheet(s) (0: refused)",sheet,isPdf:false);
				});
				listBoxes.AddRange(WindowRig.Run(() => {
					Sheet sheet=Fill(patient,listRxPats,isSaidRaw:false);
					bool mayGoOn=SheetTextCutL.MayGoOn(sheet,isPaper:false,isPdf:true);
					Say("PDF: may go on without a word from staff: "+mayGoOn);
					SheetTextCutL.FuncAskOverride=x => { Say("Asked: "+x); return true; };
					try {
						if(!mayGoOn) {//a question about an address is answered with Yes; a refusal stays one
							mayGoOn=SheetTextCutL.MayGoOn(sheet,isPaper:false,isPdf:true);
							Say("PDF: with Yes to a question: "+mayGoOn);
						}
					}
					finally {
						SheetTextCutL.FuncAskOverride=null;
					}
					if(!mayGoOn) {
						refused="PDF REFUSED";
						return;
					}
					//OpenPmsDental.SheetPrinting, by reflection: this project has no reference to PDFsharp
					MethodInfo methodCreate=typeof(OpenPmsDental.SheetPrinting).GetMethods().Single(x => x.Name=="CreatePdf");
					object pdfDocument=methodCreate.Invoke(null,methodCreate.GetParameters().Select(x => x.ParameterType==typeof(Sheet) ? sheet : x.Name=="doSave" ? false : (object?)null).ToArray())!;
					pages=(int)pdfDocument.GetType().GetProperty("PageCount")!.GetValue(pdfDocument)!;
					Assert.AreEqual(true,typeof(OpenPmsDental.SheetPrinting).GetMethods().Single(x => x.Name=="SavePdfToFile").Invoke(null,new object[] { pdfDocument,path+".pdf" }));
					SayPlaces("PDF, "+pages+" page(s)",sheet,isPdf:true);
				}));
				Say("Message boxes: "+(listBoxes.Count==0 ? "none" : string.Join(" | ",listBoxes)));
				string report=string.Join("\r\n",_listReport);
				Assert.AreEqual((1,1),(papers,pages),report);
				Assert.AreEqual(0,listBoxes.Count,report);
				Assert.AreEqual(number==1 ? 0 : 2,_countVoid,report);
				Assert.AreEqual("",string.Join(", ",_listCut),report);
				Say("RESULT papers="+papers+" pdfpages="+pages+" "+refused);
			}
			catch(Exception ex) {
				Say("FAILED: "+ex);
				throw;
			}
			finally {
				ODBuild.IsUnitTest=true;
				Logger.CloseLogger();
				if(Directory.Exists(Logger.LoggerDirOverride)) {
					foreach(string file in Directory.GetFiles(Logger.LoggerDirOverride,"*",SearchOption.AllDirectories)) {
						log+=File.ReadAllText(file);
					}
					Say("LOG:\r\n"+log);
				}
				RoutedConnection.Arrange(() => {//only what was made here
					foreach(RxPat rxPat in listRxPats) {
						DataCore.NonQ("DELETE FROM rxpat WHERE RxNum="+POut.Long(rxPat.RxNum)+" AND PatNum="+POut.Long(patNum));
					}
					if(patNum>0) {
						DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(patNum)+" AND LName='Sample'");
					}
					if(clinicNum>0) {
						DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum="+POut.Long(clinicNum)+" AND Abbr='SHTRIAL'");
					}
				});
				File.WriteAllLines(path+".txt",_listReport);
			}
			StringAssert.Contains(log,"CONTROL LINE","Else the next line shows nothing.");
			Assert.IsFalse(log.Contains("it is used as it came"),"The layouts of the two don't have the same fields: "+log);
		}

		///<summary>OpenPmsDental.SheetPrinting, by reflection: this project has no reference to PDFsharp.</summary>
		///<param name="path">It is saved there, to be looked at.</param>
		private static int CountPdfPages(Sheet sheet,string path) {
			MethodInfo methodCreate=typeof(OpenPmsDental.SheetPrinting).GetMethods().Single(x => x.Name=="CreatePdf");
			object pdfDocument=methodCreate.Invoke(null,methodCreate.GetParameters().Select(x => x.ParameterType==typeof(Sheet) ? sheet : x.Name=="doSave" ? false : (object?)null).ToArray())!;
			int countPages=(int)pdfDocument.GetType().GetProperty("PageCount")!.GetValue(pdfDocument)!;//not to be read once it is saved
			Assert.AreEqual(true,typeof(OpenPmsDental.SheetPrinting).GetMethods().Single(x => x.Name=="SavePdfToFile").Invoke(null,new object[] { pdfDocument,path }));
			return countPages;
		}

		///<summary>The server says who the patient is, once the name has no room.</summary>
		private static void AssertIsShortened(Sheet sheet) {
			SheetField field=sheet.SheetFields.Single(x => x.FieldName=="nameFL");
			(field.Width,field.Height)=(120,14);
			(field.HeightBefore,field.YPosBefore)=(-1,-1);
			sheet.People=null;
			string asked="";
			SheetTextCutL.FuncAskOverride=x => {
				asked=x;
				return true;
			};
			try {
				Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
				StringAssert.Contains(asked,"- the patient's name: M. Papertrail-Longlastname");
			}
			finally {
				SheetTextCutL.FuncAskOverride=null;
			}
		}

		///<summary>A label, a slip and a letter with long names and addresses: nothing is lost, and the places are the program's.</summary>
		[TestMethod]
		[DataRow(SheetInternalType.LabelPatientMail)]
		[DataRow(SheetInternalType.LabelPatientLFAddress)]
		[DataRow(SheetInternalType.ReferralSlip)]
		[DataRow(SheetInternalType.PatientLetter)]
		[DataRow(SheetInternalType.ReferralLetter)]
		[DataRow(SheetInternalType.LabSlip)]
		public void OtherSheets(SheetInternalType sheetInternalType) {
			if(_folder=="") {
				Assert.Inconclusive("API trial, built-in sheets: NOT RUN. OPMS_TRIAL_SHEETS names no folder.");
			}
			Directory.CreateDirectory(_folder);
			Connect();
			long patNum=0;
			long referralNum=0;
			long labCaseNum=0;
			long laboratoryNum=0;
			try {
				RoutedConnection.Arrange(() => {
					Patient patient=PatientT.CreatePatient(lName:"Papertrail-Longlastname",fName:"Maximiliana",priProvNum:1);
					patNum=patient.PatNum;
					Patient patientOld=patient.Copy();
					(patient.Address,patient.Address2,patient.City,patient.State,patient.Zip)=("12345 Southwest Extraordinarily Long Example Boulevard","Building 27, Apartment 1204B","Example-upon-Longriver","WA","98000-1234");
					Patients.Update(patient,patientOld);
					Referral referral=new Referral { FName="Bartholomew",LName="Overlongname-Specialistson",MName="",Title="DMD",Address="12345 North Sample Boulevard Extension, Building 12",Address2="",City="Sampletown",ST="WA",Zip="98000",
						Telephone="5555550123",IsDoctor=true };
					referralNum=Referrals.Insert(referral);
					if(sheetInternalType==SheetInternalType.LabSlip) {
						laboratoryNum=Laboratories.Insert(new Laboratory { Description="Sheets Trial Laboratory",Phone="5555550123",Address="1 Sample St",City="Sampletown",State="WA",Zip="98000",Notes="",Email="lab@example.com",WirelessPhone="" });
						labCaseNum=LabCases.Insert(new LabCase { PatNum=patNum,LaboratoryNum=laboratoryNum,ProvNum=1,Instructions="Synthetic" });
					}
				});
				Referrals.RefreshCache();
				List<string> listBoxes=WindowRig.Run(() => {
					SheetDef sheetDef=SheetsInternal.GetSheetDef(sheetInternalType);
					Sheet sheet=SheetUtil.CreateSheet(sheetDef,patNum);
					sheet.Parameters.Where(x => x.ParamName=="PatNum").ToList().ForEach(x => x.ParamValue=patNum);
					sheet.Parameters.Where(x => x.ParamName=="ReferralNum").ToList().ForEach(x => x.ParamValue=referralNum);
					sheet.Parameters.Where(x => x.ParamName=="LabCaseNum").ToList().ForEach(x => x.ParamValue=labCaseNum);
					Assert.IsTrue(FormOpenL.TryFill(sheet),"Not filled.");
					CollectionAssert.AreEquivalent(sheetDef.SheetFieldDefs.Select(x => x.FieldType+" "+x.XPos+","+x.YPos+" "+x.Width+"x"+x.Height).ToArray(),
						sheet.SheetFields.Select(x => x.FieldType+" "+x.XPos+","+x.YPos+" "+x.Width+"x"+x.Height).ToArray(),"The places are the program's.");
					Assert.IsTrue(sheet.SheetFields.Exists(x => x.FieldValue.Contains("Papertrail")),"The patient is not on it.");
					Sheet sheetPdf=sheet.Copy();
					Assert.AreEqual(1,Print(sheet,Path.Combine(_folder,sheetInternalType.ToString())));
					Assert.AreEqual(1,CountPdfPages(sheetPdf,Path.Combine(_folder,sheetInternalType+".pdf")));
					if(sheetInternalType==SheetInternalType.LabelPatientMail) {
						AssertIsShortened(sheetPdf);
					}
				});
				Assert.AreEqual(0,listBoxes.Count,string.Join(" | ",listBoxes));
			}
			finally {
				RoutedConnection.Arrange(() => {//only what was made here
					if(patNum>0) {
						DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(patNum)+" AND LName='Papertrail-Longlastname'");
					}
					if(labCaseNum>0) {
						DataCore.NonQ("DELETE FROM labcase WHERE LabCaseNum="+POut.Long(labCaseNum)+" AND PatNum="+POut.Long(patNum));
					}
					if(laboratoryNum>0) {
						DataCore.NonQ("DELETE FROM laboratory WHERE LaboratoryNum="+POut.Long(laboratoryNum)+" AND Description='Sheets Trial Laboratory'");
					}
					if(referralNum>0) {
						DataCore.NonQ("DELETE FROM referral WHERE ReferralNum="+POut.Long(referralNum)+" AND LName='Overlongname-Specialistson'");
					}
				});
			}
		}
	}
}
