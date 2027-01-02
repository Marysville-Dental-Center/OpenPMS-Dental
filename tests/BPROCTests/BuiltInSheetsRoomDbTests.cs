// The program asks before it prints a sheet whose text does not fit (SheetTextFit). Its own sheets have room: with ordinary data none of them is asked about, and with long but real-life data (a name of 25
// letters, a long practice, carrier, employer, address) only the few fields named here, which have no free room around them. The prescriptions have tests of their own (SheetCutTextDbTests, RxPrintDbTests).
// Invented data only. With OPMS_BUILTIN_SHEET_PICTURES, a folder, the first page of each sheet is saved there as it prints with the long data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class BuiltInSheetsRoomDbTests {
		///<summary>Fields, parted by blanks; what stands there ordinarily; and something long that a practice can have.</summary>
		private static readonly (string fields,string ordinary,string longer)[] _arrayValues={
			("medlab.ClinicalInfo","Sample information","Antibiotic for seven days, nothing eaten since midnight"),
			("nameFL patient.nameFL referral.nameFL Patient Subscriber referredFrom ICEName ins1SubscriberNameF ins2SubscriberNameF","Jane Sample","Alexandra Sample-Thompson"),
			("nameLF guarantor","Sample, Jane","Sample-Thompson, Alexandra"),
			("LName patient.LName","Sample","Sample-Thompson"),
			("FName patient.FName","Jane","Alexandra"),
			("Preferred","Janie","Alexandra"),
			("MiddleI patient.MiddleI","A","M"),
			("patient.priProvNameFL prov.nameFormal patient.provider ProvName appt.providers","Sam Example, DDS","Christopher Example-Sampleton, DDS"),
			("priProvName","Sample, Sam, DDS","Example-Sampleton, Christopher, DDS"),
			("medlab.provNameLF","Sample, Sam","Example-Sampleton, Christopher"),
			("patient.salutation referral.salutation","Dear Jane:","Dear Alexandra:"),
			("PracticeTitle practiceTitle PayeeName","Sample Dental","Sampletown Family and Cosmetic Dentistry"),
			("PracticeAddress practiceAddress patient.address referral.address address Address lab.Address PayerAddress","1 Sample St","12345 Northeast Sampleton Boulevard"),
			("practiceCityStateZip patient.cityStateZip referral.cityStateZip cityStateZip lab.CityStZip","Sampletown, WA 98000","North Sampletown Heights, WA 98000-1234"),
			("practiceAddrCityStZip patient.addrCityStZip","1 Sample St\r\nSampletown, WA 98000","12345 Northeast Sampleton Boulevard\r\nNorth Sampletown Heights, WA 98000-1234"),
			("PracticePh referral.phone HmPhone WkPhone WirelessPhone ICEPhone ins1CarrierPhone ins2CarrierPhone patient.HmPhone patient.WkPhone patient.WirelessPhone lab.Phone clinicPhone","(555)555-0123","(555)555-0123"),
			("Address2","","Building 12, Apartment 3456"),
			("City PayerCity","Sampletown","North Sampletown Heights"),
			("State PayerState","WA","WA"),
			("Zip PayerZip","98000","98000-1234"),
			("Email","jane@example.com","alexandra.sample-thompson@mail.example.com"),
			("SSN patient.SSN","123-45-6789","123-45-6789"),
			("Birthdate patient.Birthdate","5/4/1980","12/30/1980"),
			("birthdate","BD: 5/4/1980","BD: 12/30/1980"),
			("CarrierName ins1CarrierName ins2CarrierName PayerName","Sample Dental Plan","Example Cross Blue Plan of Northern Sampleland"),
			("ins1EmployerName ins2EmployerName","Sample Shop","Sampletown Regional Medical Center"),
			("ins1GroupName ins2GroupName","Sample Group","Sampletown School District 12"),
			("ins1GroupNum ins2GroupNum","12345","1234567-0012"),
			("ins1SubscriberID ins2SubscriberID","123456789","ABC123456789012"),
			("ins1Relat ins2Relat","Self","SignifOther"),
			("PreferContactMethod PreferConfirmMethod PreferRecallMethod","Email","WirelessPh"),
			("lab.Description","Sample Lab","Sampletown Crown and Bridge Laboratory"),
			("prov.stateLicence","DE12345","DE00012345"),
			("labcase.DateTimeDue","1/5/2027  9:00 AM","12/30/2026  10:30 AM"),
			("weekdayDateTime","Tue   1/5/2027  9:00 AM","Wed   12/30/2026  10:30 AM"),
			("length","1 hours, 0 minutes","2 hours, 30 minutes"),
			("appt.length","60 minutes","150 minutes"),
			("appt.timeDate","9:00 AM  1/5/2027","10:30 AM  12/30/2026"),
			("ChartNumber","SA1234","SAMPLE012345"),
			("PatNum patient.PatNum medlab.PatIDLab medlab.PatIDAlt","1234","123456"),
			("today.DayDate","Tuesday, 1/5/2027","Wednesday, 12/30/2026"),
			("dateTime.Today dateToday DateOfAgreement deposit.DateDeposit DateScreenGroup DateEffective DateService DatePayerReceived date statement.DateSent medlab.dateEntered","1/5/2027","12/30/2026"),
			("sheet.DateTimeSheet medlab.DateTimeCollected medlab.DateTimeReported","1/5/2027 9:00 AM","12/30/2026 10:30 AM"),
			("APR","0.0","12.5"),
			("Principal totalFinanceCharge totalCostOfLoan depositTotal InsPaid ClaimFee PatientResponsibility","$120.00","$12,345.67"),
			("Description","Sample School","Sampletown Elementary School, Grades 1 to 6"),
			("County","Sample","North Sampleland"),
			("Age","12","12"),
			("toothNum","3","1,16,17,32"),
			("depositItemCount","12","14"),
			("PayeeId medlab.ProvNPI","1234567890","1234567890"),
			("TransHandlingDesc","Remittance Information Only","Payment Accompanies Remittance Advice"),
			("PaymentMethod","Check","Automated Clearing House (ACH)"),
			("PayerID","12345","1234567890"),
			("PayerContactInfo","(555)555-0123","PROVIDER SERVICES TE: 5555550123 EM: providers@example.com"),
			("Check#","123456","123456789012345"),
			("Status","Processed as Primary","Processed as Primary, Forwarded to Additional Payer(s)"),
			("PayorControlNum","2026123456","20261230123456789012"),
			("ClaimIdentifier","1234/5678","1234567/12345678"),
			("ClaimIndexNum","1","123"),
			("accountName","Checking","Sampletown Bank Operating Account"),
			("bankNumber","123456","12-3456789"),
			("checkNumber","1001","100123"),
			("payee","Sample Supply","Sampletown Dental Supply and Equipment Company"),
			("amount","$1,250.00","$12,345.67"),
			("amountInWords","One thousand two hundred fifty and 00/100","Twelve thousand three hundred forty-five and 67/100"),
			("memo","Supplies","Invoice 123456, gloves and impression material, December"),
			("accountNumber","Account Number 1234","Account Number 123456"),
			("totalLabel","Total:","Sum of Balances:"),
			("insEstLabel","-Ins Estimate:","-Ins Estimate:"),
			("balanceLabel","=Balance:","=Balance:"),
			("totalValue","120.00","12,345.67"),
			("insEstValue","20.00","1,234.56"),
			("balanceValue","100.00","11,111.11"),
			("statementReceiptInvoice","RECEIPT","INVOICE #1234567"),
			("billingAddress","Jane Sample\r\n1 Sample St\r\nSampletown, WA 98000","Alexandra Sample-Thompson\r\n12345 Northeast Sampleton Boulevard\r\nBuilding 12, Apartment 3456\r\nNorth Sampletown Heights, WA 98000-1234"),
			("Gender patient.Gender","Female","Female"),
			("GradeLevel","First","Kindergarten"),
			("Race/Ethnicity","White","AfricanAmerican"),
			("PlaceOfService","Office","AmbulatorySurgicalCenter"),
			("Urgency","NeedsCare","NeedsCare"),
			("medlab.SpecimenIDAlt","1234","1234567890"),
			("medlab.PatAccountNum","1234","12345678"),
			("medlab.TotalVolume","","1000 ml"),
			("medlab.PatAge","046/08/26","046/08/26"),
			("medlab.PatFasting","Yes","Yes"),
			("medlab.ProvID","1234","A123456789"),
			("medlab.SpecimenID","1234","123-456-7890-1"),
			("inputMed1 inputMed2 inputMed3 inputMed4 inputMed5 inputMed6 inputMed7 inputMed8 inputMed9 inputMed10","Aspirin","Hydrochlorothiazide/Lisinopril 20 mg"),
			("depositItem01 depositItem02 depositItem03 depositItem04 depositItem05 depositItem06 depositItem07 depositItem08 depositItem09 depositItem10 depositItem11 depositItem12 depositItem13 depositItem14 depositItem15 depositItem16 depositItem17 depositItem18","      120.00","   12,345.67"),
		};
		///<summary>The same for what stands in a fixed text in brackets.</summary>
		private static readonly (string fields,string ordinary,string longer)[] _arrayValuesInText={
			("nameFL subscriberNameFL subscriber2NameFL guarantorNameFL","Jane Sample","Alexandra Sample-Thompson"),
			("dateToday DateFirstVisit dateRecallDue","1/5/2027","12/30/2026"),
			("clinicPhone","(555)555-0123","(555)555-0123"),
			("clinicAddress","1 Sample St","12345 Northeast Sampleton Boulevard"),
			("clinicCityStZip","Sampletown, WA 98000","North Sampletown Heights, WA 98000-1234"),
			("age","46","46"),
			("gender","Female","Female"),
			("practiceTitle","Sample Dental","Sampletown Family and Cosmetic Dentistry"),
			("BillingType","Standard","Standard Account, No Finance Charge"),
			("PatNum","1234","123456"),
			("carrierName carrier2Name","Sample Dental Plan","Example Cross Blue Plan of Northern Sampleland"),
		};
		///<summary>What practices write there themselves, of any length: it is theirs to shorten.</summary>
		private static readonly string[] _arrayFree={ "misc","notes","splits","labcase.Instructions","Comments" };
		///<summary>No free room around it, neither beside nor below, and smaller letters are not enough.</summary>
		private static readonly string[] _arrayWithoutRoom={ "ERA PayerContactInfo" };
		private static readonly SheetInternalType[] _arrayNotHere={ SheetInternalType.Rx,SheetInternalType.RxMulti,SheetInternalType.RxInstruction,SheetInternalType.PatientDashboard,
			SheetInternalType.PatientDashboardToothChart,SheetInternalType.ChartModule };

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static Dictionary<string,string> GetValues((string fields,string ordinary,string longer)[] arrayValues,bool isLong) {
			return arrayValues.SelectMany(x => x.fields.Split(' ').Select(y => (y,isLong ? x.longer : x.ordinary))).ToDictionary(x => x.y,x => x.Item2);
		}

		///<summary>The sheet's texts, lines and frames, filled. listWithoutValue: fields that this test has no value for.</summary>
		private static Sheet Fill(SheetInternalType sheetInternalType,bool isLong,List<string> listWithoutValue) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(sheetInternalType);
			Dictionary<string,string> dictValues=GetValues(_arrayValues,isLong);
			Dictionary<string,string> dictInText=GetValues(_arrayValuesInText,isLong);
			Sheet sheet=new Sheet { SheetType=sheetDef.SheetType,Description=sheetDef.Description,FontName=sheetDef.FontName,FontSize=sheetDef.FontSize,Width=sheetDef.Width,Height=sheetDef.Height,
				IsLandscape=sheetDef.IsLandscape,Parameters=new List<SheetParameter>(),SheetFields=new List<SheetField>() };
			foreach(SheetFieldDef x in sheetDef.SheetFieldDefs.Where(x => x.FieldType.In(SheetFieldType.InputField,SheetFieldType.OutputText,SheetFieldType.StaticText,SheetFieldType.ComboBox,SheetFieldType.Line,
				SheetFieldType.Rectangle)))
			{
				string value=x.FieldValue??"";
				if(x.FieldType==SheetFieldType.StaticText) {
					value=Regex.Replace(value,@"\[(\w+)\]",y => {
						if(dictInText.TryGetValue(y.Groups[1].Value,out string? text)) {
							return text;
						}
						if(x.GrowthBehavior==GrowthBehaviorEnum.None) {
							listWithoutValue.Add(sheetInternalType+" "+y.Value);
						}
						return "text";
					});
				}
				else if(x.FieldType.In(SheetFieldType.InputField,SheetFieldType.OutputText,SheetFieldType.ComboBox)) {
					if(!dictValues.TryGetValue(x.FieldName,out string? text)) {
						text=x.FieldName=="isTransfer" || x.FieldName=="sendClinicCEMT" ? "" : "Sample";
						if(text!="" && x.GrowthBehavior==GrowthBehaviorEnum.None && !_arrayFree.Contains(x.FieldName)) {
							listWithoutValue.Add(sheetInternalType+" "+x.FieldName);
						}
					}
					value=x.FieldType==SheetFieldType.ComboBox ? text+";"+text : text;
				}
				sheet.SheetFields.Add(new SheetField { FieldType=x.FieldType,FieldName=x.FieldName,FieldValue=value,XPos=x.XPos,YPos=x.YPos,Width=x.Width,Height=x.Height,FontName=x.FontName,FontSize=x.FontSize,
					FontIsBold=x.FontIsBold,GrowthBehavior=x.GrowthBehavior,TextAlign=x.TextAlign,ItemColor=x.ItemColor,ReportableName="",UiLabelMobile="",RadioButtonValue="",RadioButtonGroup="",UiLabelMobileRadioButton="" });
			}
			return sheet;
		}

		private static IEnumerable<SheetInternalType> GetTypes() {
			return Enum.GetValues(typeof(SheetInternalType)).Cast<SheetInternalType>().Except(_arrayNotHere);
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void BuiltInSheets_HaveRoom(bool isLong) {
			List<string> listFound=new List<string>();
			List<string> listWithoutValue=new List<string>();
			foreach(SheetInternalType sheetInternalType in GetTypes()) {
				Sheet sheet=Fill(sheetInternalType,isLong,listWithoutValue);
				foreach(bool isPdf in new[] { false,true }) {
					listFound.AddRange(SheetTextFit.FindCutBefore(sheet,isPdf).Select(x => sheetInternalType+" "+SheetTextFit.GetName(x)));
				}
			}
			Assert.AreEqual("",string.Join("; ",listWithoutValue.Distinct()),"Give a new field of a built-in sheet a value here.");
			CollectionAssert.AreEquivalent(isLong ? _arrayWithoutRoom : Array.Empty<string>(),listFound.Distinct().ToArray(),string.Join("; ",listFound.Distinct()));
		}

		///<summary>Also when a field has grown, no text stands in another one, and a label keeps to its one page. A name in bold over the next field's empty end is none: what counts is where letters are.</summary>
		[TestMethod]
		public void BuiltInSheets_WithLongData_NothingTouches() {
			List<string> listFound=new List<string>();
			string folder=Environment.GetEnvironmentVariable("OPMS_BUILTIN_SHEET_PICTURES")??"";
			foreach(SheetInternalType sheetInternalType in GetTypes()) {
				Sheet sheetOrdinary=Fill(sheetInternalType,isLong:false,new List<string>());
				Sheet sheet=Fill(sheetInternalType,isLong:true,new List<string>());
				HashSet<string> hashSetBefore=FindTouching(sheetOrdinary).ToHashSet();
				listFound.AddRange(FindTouching(sheet).Where(x => !hashSetBefore.Contains(x)).Select(x => sheetInternalType+": "+x));
				if(folder!="" && sheetInternalType!=SheetInternalType.MedLabResults) {//its head needs a lab's record
					Draw(Fill(sheetInternalType,isLong:true,new List<string>()),Path.Combine(folder,sheetInternalType+".png"));
				}
			}
			Assert.AreEqual(0,listFound.Count,string.Join("\r\n",listFound));
		}

		private static List<string> FindTouching(Sheet sheet) {
			Margins margins=new Margins(0,0,40,60);
			Sheets.SetPageMargin(sheet,margins);
			SheetUtil.CalculateHeights(sheet,null,null,true,margins.Top,margins.Bottom,isPrintingOnly:true);
			List<(SheetField field,Rectangle rectangle)> listTexts=sheet.SheetFields.Where(x => !x.FieldType.In(SheetFieldType.Line,SheetFieldType.Rectangle) && x.FieldValue!="" && x.Width>2)
				.Select(x => (x,GetLetters(x,sheet))).ToList();
			List<string> listTouching=new List<string>();
			for(int i=0;i<listTexts.Count;i++) {
				for(int j=i+1;j<listTexts.Count;j++) {
					if(listTexts[i].rectangle.IntersectsWith(listTexts[j].rectangle)) {
						listTouching.Add(SheetTextFit.GetName(listTexts[i].field)+" and "+SheetTextFit.GetName(listTexts[j].field));
					}
				}
				if(Sheets.SheetTypeIsSinglePage(sheet.SheetType) && (listTexts[i].rectangle.Bottom>sheet.HeightPage || listTexts[i].rectangle.Right>sheet.WidthPage)) {
					listTouching.Add(SheetTextFit.GetName(listTexts[i].field)+" and the end of the page");
				}
			}
			return listTouching;
		}

		///<summary>Where the letters are, as GDI+ lays them out on paper: without the sixth of an em at each end, and without the tails of the last line.</summary>
		private static Rectangle GetLetters(SheetField field,Sheet sheet) {
			bool isComboBox=field.FieldType==SheetFieldType.ComboBox;
			using Font font=new Font(isComboBox ? sheet.FontName : field.FontName,isComboBox ? field.Height*0.58f : field.FontSize,field.FontIsBold ? FontStyle.Bold : FontStyle.Regular);
			string text=(isComboBox ? field.FieldValue.Split(';')[0] : field.FieldValue).TrimEnd();
			using Bitmap bitmap=new Bitmap(1,1);
			bitmap.SetResolution(600,600);
			using Graphics g=Graphics.FromImage(bitmap);
			g.PageUnit=GraphicsUnit.Pixel;
			SizeF sizeF=g.MeasureString(text,font,new SizeF(field.Width*1.04f*6,100000f));
			float em=font.Size/72*100;
			int width=(int)((sizeF.Width/6-em/3)/1.03f);
			int height=(int)Math.Min(SheetTextDrawing.MeasurePrinted(text,font,field.Width,field.TextAlign).baseline,field.Height*1.04f);
			int x=field.TextAlign==System.Windows.Forms.HorizontalAlignment.Right ? field.XPos+field.Width-width : field.TextAlign==System.Windows.Forms.HorizontalAlignment.Center ? field.XPos+(field.Width-width)/2
				: field.XPos+(int)(em/6);
			return new Rectangle(x,field.YPos+2,width,Math.Max(height-2,1));
		}

		///<summary>The first page, as SheetPrintingJob gives it to a printer, at 200 dots per inch.</summary>
		private static void Draw(Sheet sheet,string path) {
			const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
			Type typeJob=typeof(FormOpenDental).Assembly.GetType("OpenPmsDental.SheetPrintingJob",true)!;
			object job=Activator.CreateInstance(typeJob,nonPublic:true)!;
			typeJob.GetMethod("LayOut",FLAGS)!.Invoke(job,new object[] { sheet,1 });
			using Bitmap bitmap=new Bitmap(sheet.WidthPage*2,sheet.HeightPage*2);
			bitmap.SetResolution(200,200);
			Graphics g=Graphics.FromImage(bitmap);//the page event disposes it
			g.Clear(Color.White);
			g.PageUnit=GraphicsUnit.Inch;
			g.PageScale=0.01f;
			Rectangle rectangle=new Rectangle(0,0,sheet.WidthPage,sheet.HeightPage);
			typeJob.GetMethod("pd_PrintPage",FLAGS)!.Invoke(job,new object?[] { null,new PrintPageEventArgs(g,rectangle,rectangle,new PageSettings()) });
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			bitmap.Save(path,ImageFormat.Png);
		}
	}
}
