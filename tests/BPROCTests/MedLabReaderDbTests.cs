// The reader of medical lab messages (docs/specs/api-hl7.md, section 8, bugs 16, 17, 22 to 41, 45 and 46; docs/port-notes/BUGS-MEDLAB.md): each bug with a message made here, read into this run's scratch
// database and a scratch image folder. Synthetic data only: fictional patients, 555-01xx phones.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class MedLabReaderDbTests {
		private const int FORM_MED_LAB_EDIT=103;//FormType.FormMedLabEdit
		private const string PROVIDER="1111111111^HOUSE^GREG^^^^^N";
		private static readonly DateTime _birthdate=new DateTime(1980,2,10);
		private readonly string _specimen="S"+Guid.NewGuid().ToString("N").Substring(0,12);
		private readonly string _name="Lab"+Guid.NewGuid().ToString("N").Substring(0,10);
		private string _atoZ="";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_atoZ=Path.Combine(Path.GetTempPath(),"bproc_medlab_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(_atoZ,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_atoZ);
			Clear();
			HL7Defs.EnableInternalForTests(HL7InternalType.MedLabv2_3);
			HL7Defs.RefreshCache();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_atoZ=="") {
				return;
			}
			Clear();
			HL7Defs.RefreshCache();
			PrefT.RevertPrefChanges();
			Directory.Delete(_atoZ,true);
		}

		private static void Clear() {
			foreach(string table in new[] { "hl7def","hl7defmessage","hl7defsegment","hl7deffield","medlab","medlabresult","medlabspecimen","medlabfacility","medlabfacattach","oidexternal" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
			DataCore.NonQ("DELETE FROM document WHERE PatNum=0");
			DataCore.NonQ("DELETE FROM alertitem WHERE FormToOpen="+FORM_MED_LAB_EDIT);
		}

		#region The messages
		///<summary>A segment with these fields; the others are empty.</summary>
		private static string Seg(string name,params (int index,string value)[] arrayFields) {
			string[] arrayValues=Enumerable.Repeat("",arrayFields.Length==0 ? 1 : arrayFields.Max(x => x.index)+1).ToArray();
			arrayValues[0]=name;
			foreach((int index,string value) in arrayFields) {
				arrayValues[index]=value;
			}
			return string.Join("|",arrayValues);
		}

		private static string Msh() {
			return Seg("MSH",(1,"^~\\&"),(2,"1100"),(3,"LAB"),(8,"ORU^R01"),(9,"C1"),(11,"2.3"));
		}

		private string Pid(string patNum="",string altPatID="",string? name=null,string birthdate="19800210") {
			return Seg("PID",(1,"1"),(2,patNum),(3,"L1"),(4,altPatID),(5,name??_name+"^Jane"),(7,birthdate+"^046^00^19"),(8,"F"),(18,"99990001"));
		}

		private string Orc(string provider=PROVIDER) {
			return Seg("ORC",(1,"RE"),(2,_specimen+"^LAB"),(3,_specimen+"^LAB"),(12,provider));
		}

		private string Obr(string test,string status="F",string dateReported="202603011400") {
			return Seg("OBR",(1,"1"),(2,_specimen+"^LAB"),(3,_specimen+"^LAB"),(4,test+"^Test "+test+"^L"),(7,"202603010800"),(14,"202603010900"),(16,PROVIDER),(22,dateReported),(24,"01"),(25,status));
		}

		private static string Obx(string id,string value="95",string dateObs="202603011200") {
			return Seg("OBX",(1,"1"),(2,"NM"),(3,id+"^Result "+id+"^L"),(5,value),(6,"mg/dL"),(7,"65-99"),(11,"F"),(14,dateObs),(15,"01"));
		}

		private static string Nte(string text) {
			return Seg("NTE",(1,"1"),(2,"L"),(3,text));
		}

		private static string Zef(string content,int sequence=1) {
			return Seg("ZEF",(1,sequence.ToString()),(2,Convert.ToBase64String(Encoding.ASCII.GetBytes(content))));
		}

		private static string Pdf(string text) {
			return "%PDF-1.4\n% "+text+"\n%%EOF\n";
		}

		private static string Spm(string id,string date="202603010800") {
			return Seg("SPM",(1,"1"),(2,id),(14,"Serum "+id),(17,date));
		}

		private static string Zps() {
			return Seg("ZPS",(1,"1"),(2,"01"),(3,"Sample Laboratory"),(4,"1 Main St^^Salem^OR^97301"),(5,"5035550100"),(7,"Dr^Sample^Pat"));
		}

		///<summary>The message whole: header, patient, these segments and the laboratory.</summary>
		private string Message(params string[] arraySegments) {
			return string.Join("\r",new[] { Msh(),Pid() }.Concat(arraySegments).Append(Zps()));
		}

		private static List<MedLab> Read(string message,string fileName="") {
			return MessageParserMedLab.Process(new MessageHL7(message),fileName,false).Select(x => MedLabs.GetOne(x)).ToList();
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		private static string GetText(long docNum) {
			Document document=Documents.GetByNum(docNum);
			Assert.AreEqual(0,document.PatNum);
			return File.ReadAllText(Path.Combine(ImageStore.GetPreferredAtoZpath(),"MedLabEmbeddedFiles",document.FileName));
		}

		private Patient NewPatient(string? lName=null,PatientStatus patientStatus=PatientStatus.Patient) {
			Patient patient=PatientT.CreatePatient(lName:lName??_name,fName:"Jane",birthDate:_birthdate);
			Patient patientOld=patient.Copy();
			patient.PatStatus=patientStatus;
			Patients.Update(patient,patientOld);
			return patient;
		}

		///<summary>As Merge Patients leaves it: the chart merged from is archived, or as patientStatus says.</summary>
		private static void Merge(Patient patientFrom,Patient patientInto,DateTime dateTime,PatientStatus patientStatus=PatientStatus.Archived) {
			PatientLinks.Insert(new PatientLink { PatNumFrom=patientFrom.PatNum,PatNumTo=patientInto.PatNum,LinkType=PatientLinkType.Merge });
			DataCore.NonQ("UPDATE patientlink SET DateTimeLink="+POut.DateT(dateTime)+" WHERE PatNumFrom="+patientFrom.PatNum+" AND PatNumTo="+patientInto.PatNum);
			DataCore.NonQ("UPDATE patient SET PatStatus="+(int)patientStatus+" WHERE PatNum="+patientFrom.PatNum);
		}

		private long GetPatNumOf(string pid) {
			return Read(string.Join("\r",Msh(),pid,Orc(),Obr("T1"),Obx("R1"),Zps())).Single().PatNum;
		}

		///<summary>A message that is refused, with the reader's own words, and has written nothing at all.</summary>
		private static void AssertRefused(string message,string reason) {
			const string COUNTS="SELECT CONCAT_WS(',',(SELECT COUNT(*) FROM medlab),(SELECT COUNT(*) FROM medlabresult),(SELECT COUNT(*) FROM medlabspecimen),(SELECT COUNT(*) FROM medlabfacility),"
				+"(SELECT COUNT(*) FROM medlabfacattach),(SELECT COUNT(*) FROM oidexternal),(SELECT COUNT(*) FROM document))";
			string counts=Scalar(COUNTS);
			string text="";
			try {
				Read(message);
			}
			catch(Exception ex) {
				text=ex.Message;
			}
			StringAssert.StartsWith(text,"Could not process the MedLab HL7 message.");
			StringAssert.Contains(text,reason);
			Assert.AreEqual(counts,Scalar(COUNTS));
		}
		#endregion The messages

		#region Orders, results, notes, specimens
		///<summary>Bug 16: the first name of a later entry of the ordering provider.</summary>
		[TestMethod]
		public void OrderingProvider_WhoseFirstEntryHasNoFirstName_KeepsTheLastName() {
			MedLab medLab=Read(Message(Orc("L77^HOUSE^^^^^^L~"+PROVIDER),Obr("T1"),Obx("R1"))).Single();
			Assert.AreEqual("HOUSE, GREG, 1111111111, L77",string.Join(", ",medLab.OrderingProvLName,medLab.OrderingProvFName,medLab.OrderingProvNPI,medLab.OrderingProvLocalID));
		}

		///<summary>Bug 17: an order that has no result yet.</summary>
		[TestMethod]
		public void AMessageWithoutResults_GivesItsOrders() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1","P"),Orc(),Obr("T2","P")));
			CollectionAssert.AreEqual(new[] { "T1 P","T2 P" },listMedLabs.Select(x => x.ObsTestID+" "+x.ResultStatus).ToList());
			Assert.AreEqual(0,listMedLabs.Sum(x => x.ListMedLabResults.Count));
			WindowRig.Run(() => {
				using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=listMedLabs };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
				WindowRig.Call(formMedLabEdit,"FormMedLabEdit_Load");
				Assert.AreEqual(0,WindowRig.Get<GridOD>(formMedLabEdit,"gridResults").ListGridRows.Count,"The lab's window opens.");
			});
		}

		///<summary>Bug 22: the file and the notes of an order without a result, after one that has a result.</summary>
		[TestMethod]
		public void AnOrderWithoutAResult_KeepsItsFileAndNotes_AndTheOneBeforeItsOwn() {
			List<MedLab> listMedLabs=Read(Message(
				Orc(),Obr("T1"),Obx("R1"),Nte("Note of the result"),
				Orc(),Obr("T2"),Zef(Pdf("second")),Nte("Note of the second order"),Nte("in two lines"),
				Orc(),Obr("T3"),Nte("Note of the third order"),Zef(Pdf("third"))));
			MedLabResult medLabResult=listMedLabs[0].ListMedLabResults.Single();
			Assert.AreEqual("R1, 95, Note of the result, 0",string.Join(", ",medLabResult.ObsID,medLabResult.ObsValue,medLabResult.Note,medLabResult.DocNum));
			Assert.AreEqual("Note of the second order\r\nin two lines",listMedLabs[1].NoteLab);
			Assert.AreEqual("Note of the third order",listMedLabs[2].NoteLab);
			medLabResult=listMedLabs[1].ListMedLabResults.Single();
			Assert.AreEqual(", , , F, PDF",string.Join(", ",medLabResult.ObsID,medLabResult.ObsValue,medLabResult.Note,medLabResult.ResultStatus,medLabResult.ObsSubType));
			Assert.AreEqual(Pdf("second"),GetText(medLabResult.DocNum));
			Assert.AreEqual(Pdf("third"),GetText(listMedLabs[2].ListMedLabResults.Single().DocNum));
			Assert.AreEqual("",listMedLabs[0].NoteLab);
		}

		///<summary>Bug 22: files of an order that has results: the first with its result, also after the result's note; each other one is kept too.</summary>
		[TestMethod]
		public void EveryFileOfAnOrder_IsKept() {
			MedLab medLab=Read(Message(Orc(),Obr("T1"),Zef(Pdf("order")),Obx("R1"),Nte("A note"),Zef(Pdf("result")),Nte("goes on"),Zef(Pdf("second")),Obx("R2"),Zef(Pdf("other")))).Single();
			List<MedLabResult> listMedLabResults=medLab.ListMedLabResults;
			CollectionAssert.AreEquivalent(new[] { ": "+Pdf("order"),"R1: "+Pdf("result"),": "+Pdf("second"),"R2: "+Pdf("other") },listMedLabResults.Select(x => x.ObsID+": "+GetText(x.DocNum)).ToList());
			Assert.AreEqual("A note\r\ngoes on",listMedLabResults.Single(x => x.ObsID=="R1").Note);
		}

		///<summary>Bug 22: nobody sees a line for a row that only has a file, on the screen or the report, and the heading of its order stays.</summary>
		[TestMethod]
		public void ARowWithOnlyAFile_IsNotShown() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1"),Zef(Pdf("first")),Orc(),Obr("T2"),Zef(Pdf("second")),Obx("R2")));
			WindowRig.Run(() => {
				using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=listMedLabs };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
				WindowRig.Call(formMedLabEdit,"FormMedLabEdit_Load");
				GridRow gridRow=WindowRig.Get<GridOD>(formMedLabEdit,"gridResults").ListGridRows.Single();
				StringAssert.StartsWith(gridRow.Cells[0].Text,"Test T2\r\n    Result R2");
			});
			DataTable table=OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(null,null,"MedLabResults",null,listMedLabs[0]);
			StringAssert.StartsWith(table.Rows.Cast<DataRow>().Single()["obsIDValue"].ToString(),"Test T2\r\n  Result R2");
		}

		///<summary>Bug 22: Edit MedLab's move to a patient, and Delete, find the file of such a row.</summary>
		[TestMethod]
		public void ARowWithOnlyAFile_IsMovedAndDeleted_WithItsFile() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1"),Zef(Pdf("first"))));
			long docNum=listMedLabs[0].ListMedLabResults.Single().DocNum;
			Patient patient=NewPatient("Attached");
			List<string> listMessages=WindowRig.Run(() => {
				using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=listMedLabs };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
				WindowRig.Call(formMedLabEdit,"FormMedLabEdit_Load");
				formMedLabEdit.PatCur=patient;
				WindowRig.Call(formMedLabEdit,"butSave_Click");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Document document=Documents.GetByNum(docNum);
			Assert.AreEqual(patient.PatNum,document.PatNum);
			string path=Path.Combine(ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath()),document.FileName);
			Assert.AreEqual(Pdf("first"),File.ReadAllText(path));
			Assert.AreEqual(0,Directory.GetFiles(Path.Combine(_atoZ,"MedLabEmbeddedFiles")).Length);
			Assert.AreEqual(0,MedLabs.DeleteLabsAndResults(MedLabs.GetOne(listMedLabs[0].MedLabNum)));
			Assert.IsFalse(File.Exists(path));
			Assert.AreEqual("0,0",Scalar("SELECT CONCAT((SELECT COUNT(*) FROM medlabresult),',',(SELECT COUNT(*) FROM document WHERE DocNum="+docNum+"))"));
		}

		///<summary>Bug 23: notes, files and specimens that repeat up to the laboratory's segment are read once, with a definition that has two kinds of note in a row too.</summary>
		[TestMethod]
		public void SegmentsThatRepeatToTheEnd_AreReadOnce() {
			string message=Message(Orc(),Obr("T1"),Obx("R1"),Zef(Pdf("one").Substring(0,9),1),Zef(Pdf("one").Substring(9),2),Nte("One"),Nte("Two"),Nte("Three"));
			void AssertOnce(string why) {
				MedLabResult medLabResult=Read(message).Single().ListMedLabResults.Single();
				Assert.AreEqual("One\r\nTwo\r\nThree",medLabResult.Note,why);
				Assert.AreEqual(Pdf("one"),GetText(medLabResult.DocNum),why);
				Assert.AreEqual(2,Read(Message(Orc(),Obr("T1"),Obx("R1"),Spm("A"),Spm("B"))).Select(x => Scalar("SELECT COUNT(*) FROM medlabspecimen WHERE MedLabNum="+x.MedLabNum)).Sum(int.Parse),why);
			}
			AssertOnce("The built-in definition.");
			HL7Def hL7Def=MedLabv2_3.GetDeepInternal(null);
			hL7Def.IsInternal=false;
			hL7Def.IsEnabled=true;
			List<HL7DefSegment> listHL7DefSegments=hL7Def.hl7DefMessages[0].ListHL7DefSegments;
			int index=listHL7DefSegments.FindLastIndex(x => x.SegmentName==SegmentNameHL7.NTE);
			HL7DefSegment hL7DefSegment=new HL7DefSegment { SegmentName=SegmentNameHL7.NTE,ItemOrder=index+1,CanRepeat=true,IsOptional=true };
			hL7DefSegment.AddField(3,"obsNote");
			listHL7DefSegments.Insert(index+1,hL7DefSegment);
			listHL7DefSegments.Skip(index+2).ToList().ForEach(x => x.ItemOrder++);
			DataCore.NonQ("DELETE FROM hl7def");
			HL7Defs.InsertDeep(hL7Def);
			Cache.Refresh(InvalidType.HL7Defs);
			AssertOnce("A practice's own definition.");
		}

		///<summary>Bug 33: a note after the order's first segment or after a specimen, and after a segment the reader does not know.</summary>
		[TestMethod]
		public void ANoteAfterTheOrderOrASpecimen_IsTheOrders() {
			MedLab medLab=Read(Message(Orc(),Nte("After ORC"),Obr("T1"),Nte("After OBR"),"DSP|1|",Nte("After another"),Obx("R1"),Nte("Of the result"),Spm("A"),Nte("After SPM"))).Single();
			Assert.AreEqual("After ORC\r\nAfter OBR\r\nAfter another\r\nAfter SPM",medLab.NoteLab);
			Assert.AreEqual("Of the result",medLab.ListMedLabResults.Single().Note);
		}

		///<summary>Bug 34: specimens of an order without a result, and before its results.</summary>
		[TestMethod]
		public void ASpecimenAfterTheOrder_IsKept() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1"),Spm("A"),Spm("B"),Orc(),Obr("T2"),Nte("A note"),Spm("C"),Obx("R2")));
			CollectionAssert.AreEqual(new[] { "A,B","C" },listMedLabs.Select(x => Scalar("SELECT GROUP_CONCAT(SpecimenID ORDER BY SpecimenID) FROM medlabspecimen WHERE MedLabNum="+x.MedLabNum)).ToList());
			Assert.AreEqual("R2",listMedLabs[1].ListMedLabResults.Single().ObsID);
		}

		///<summary>Bug 27: a test order that ends before its status.</summary>
		[TestMethod]
		public void AnOrderWithoutAStatus_IsFinal() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Seg("OBR",(1,"1"),(4,"T1^Test T1^L")),Obx("R1"),Orc(),Obr("T2",""),Orc(),Obr("T3","C"),Orc()));
			CollectionAssert.AreEqual(new[] { ResultStatus.F,ResultStatus.F,ResultStatus.C,ResultStatus.F },listMedLabs.Select(x => x.ResultStatus).ToList());
		}

		///<summary>Bug 37: every test order of an order segment is an order of its own.</summary>
		[TestMethod]
		public void ASecondTestOrder_IsAnOrderOfItsOwn() {
			List<MedLab> listMedLabs=Read(Message(Nte("Of the patient"),Orc(),Nte("Of ORC"),Obr("T1"),Nte("N1"),Obx("R1"),Spm("A"),Obr("T2","P"),Nte("N2"),Obx("R2"),Zef(Pdf("two")),Obr("T3"),Zef(Pdf("three")),Orc(),Obr("T4"),Obx("R4")));
			CollectionAssert.AreEqual(new[] { "T1 F Of ORC\r\nN1 R1 A","T2 P N2 R2 ","T3 F   ","T4 F  R4 " },listMedLabs.Select(x => x.ObsTestID+" "+x.ResultStatus+" "+x.NoteLab+" "
				+string.Join(",",x.ListMedLabResults.Select(y => y.ObsID))+" "+Scalar("SELECT COALESCE(GROUP_CONCAT(SpecimenID),'') FROM medlabspecimen WHERE MedLabNum="+x.MedLabNum)).ToList());
			Assert.IsTrue(listMedLabs.All(x => x.SpecimenID==_specimen && x.SpecimenIDFiller==_specimen && x.OrderingProvNPI=="1111111111" && x.OrderingProvFName=="GREG" && x.NotePat=="Of the patient"
				&& x.SendingApp=="1100" && x.PatAccountNum=="99990001"));
			Assert.AreEqual(Pdf("two"),GetText(listMedLabs[1].ListMedLabResults.Single().DocNum));
			Assert.AreEqual(Pdf("three"),GetText(listMedLabs[2].ListMedLabResults.Single().DocNum));
		}

		private static List<GridRow> GetGridRows(List<MedLab> listMedLabs) {
			List<GridRow> listGridRows=new List<GridRow>();
			WindowRig.Run(() => {
				using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=listMedLabs };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
				WindowRig.Call(formMedLabEdit,"FormMedLabEdit_Load");
				listGridRows=WindowRig.Get<GridOD>(formMedLabEdit,"gridResults").ListGridRows.ToList();
			});
			return listGridRows;
		}

		private static List<string> GetReport(MedLab medLab,string column="obsIDValue") {
			return OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(null,null,"MedLabResults",null,medLab).Rows.Cast<DataRow>().Select(x => x[column].ToString()!).ToList();
		}

		///<summary>Bug 39: two laboratories with one footnote number.</summary>
		[TestMethod]
		public void AResultOfTwoLaboratories_ShowsBoth() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1"),Obx("R1"),Obx("R2").Replace("|01","|02"))
				+"\r"+Seg("ZPS",(1,"2"),(2,"01"),(3,"Second Laboratory"),(4,"2 Main St^^Salem^OR^97301"))+"\r"+Seg("ZPS",(1,"3"),(2,"02"),(3,"Second Laboratory"),(4,"2 Main St^^Salem^OR^97301")));
			List<GridRow> listGridRows=GetGridRows(listMedLabs);
			CollectionAssert.AreEqual(new[] { "01, 02","02" },listGridRows.Select(x => x.Cells[4].Text.Trim()).ToList());
			CollectionAssert.AreEqual(new[] { "01, 02","02" },GetReport(listMedLabs[0],"facilityID").Select(x => x.Trim()).ToList());
			CollectionAssert.AreEqual(new[] { "Sample Laboratory","Second Laboratory" },MedLabFacilities.GetFacilityList(listMedLabs,out _).Select(x => x.FacilityName).ToList());
		}

		///<summary>Bug 41: a result the report leaves out does not take the heading along.</summary>
		[TestMethod]
		public void AnOrderWhoseFirstResultIsEmpty_KeepsItsHeading() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1"),Obx("R1",""),Obx("R2"),Obx("R3")));
			List<string> listRows=GetGridRows(listMedLabs).Select(x => x.Cells[0].Text).ToList();
			Assert.AreEqual(2,listRows.Count);
			StringAssert.StartsWith(listRows[0],"Test T1\r\n    Result R2");
			StringAssert.StartsWith(listRows[1],"    Result R3");
			listRows=GetReport(listMedLabs[0]);
			StringAssert.StartsWith(listRows[0],"Test T1\r\n  Result R2");
			StringAssert.StartsWith(listRows[1],"  Result R3");
		}
		#endregion Orders, results, notes, specimens

		#region What cannot be read
		///<summary>Bug 26: no such day or month, in every date of a message; an hour or minute that cannot be is as one that is missing.</summary>
		[TestMethod]
		public void AnImpossibleDate_IsStoredBlank() {
			NewPatient();
			MedLab medLab=Read(string.Join("\r",Msh(),Pid(birthdate:"19801310"),Orc(),Obr("T1",dateReported:"202613011400"),Obx("R1",dateObs:"202603000800"),Spm("A","202602300800"),Zps())).Single();
			Assert.AreEqual(DateTime.MinValue,medLab.DateTimeReported);
			Assert.AreEqual(new DateTime(2026,3,1,8,0,0),medLab.DateTimeCollected);
			Assert.AreEqual(DateTime.MinValue,medLab.ListMedLabResults.Single().DateTimeObs);
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM medlabspecimen WHERE MedLabNum="+medLab.MedLabNum+" AND DateTimeCollected<'1880-01-01'"));
			Assert.AreEqual(0,medLab.PatNum,"By the name alone nobody is found.");
			Assert.AreEqual(new DateTime(2026,3,1),FieldParserMedLab.DateTimeParse("202603012461"));
			Assert.AreEqual(new DateTime(2026,3,1,23,0,0),FieldParserMedLab.DateTimeParse("202603012361"));
			Assert.AreEqual(DateTime.MinValue,FieldParserMedLab.DateTimeParse("000003011200"));
			//Medical Labs shows it whatever dates it lists, and the window that attaches it to a patient opens.
			Assert.AreEqual(medLab.MedLabNum,MedLabs.GetOrdersForPatient(null,false,true,DateTime.Today.AddMonths(-3),DateTime.Today,new List<Clinic>()).Single().MedLabNum);
			WindowRig.Run(() => {
				using FormMedLabPatSelect formMedLabPatSelect=new FormMedLabPatSelect { ListMedLabs=new List<MedLab> { medLab } };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabPatSelect.Handle);
				WindowRig.Call(formMedLabPatSelect,"FormMedLabPatSelect_Load");
			});
		}

		///<summary>Bugs 24 and 28: refused whole, before anything is written.</summary>
		[TestMethod]
		public void AMessageBuiltWrong_IsRefusedBeforeAnythingIsWritten() {
			Patient patient=NewPatient();
			string pid=Pid(patient.PatNum.ToString(),"ALT1");
			string Join(params string[] arraySegments) {
				return string.Join("\r",new[] { Msh(),pid }.Concat(arraySegments));
			}
			AssertRefused(Join(Orc(),Obr("T1"),Obx("R1")),"ZPS");
			AssertRefused(Join(Obr("T1"),Obx("R1"),Zps()),"ORC");
			AssertRefused(Join(Zps()),"ORC");
			AssertRefused(Join(Obr("T0"),Orc(),Obr("T1"),Obx("R1"),Zps()),"OBR segment before");
			AssertRefused(Join(Obx("R0"),Orc(),Obr("T1"),Obx("R1"),Zps()),"OBX segment before");
			AssertRefused(Join(Zef(Pdf("lost")),Orc(),Obr("T1"),Obx("R1"),Zps()),"ZEF segment before");
			AssertRefused(Join(Spm("A"),Orc(),Obr("T1"),Obx("R1"),Zps()),"SPM segment before");
			AssertRefused(Join(Orc(),Obr("T1"),Obx("R1"),Zps(),Nte("after")),"after a ZPS");
			AssertRefused(Join(Orc(),Obr("T1"),Obx("R1"),Msh(),Pid(),Orc(),Obr("T2"),Obx("R2"),Zps()),"second MSH");
			AssertRefused(Join(Orc(),Obr("T1"),Obx("R1"),Pid(),Orc(),Obr("T2"),Obx("R2"),Zps()),"second PID");
			Assert.AreEqual(patient.PatNum,Read(Join(Nte("Of the patient"),Orc(),Obr("T1"),Obx("R1"),Zps())).Single().PatNum);
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM oidexternal WHERE IDExternal='ALT1' AND IDInternal="+patient.PatNum));
		}

		///<summary>Bug 29: a file that is no PDF, or cannot be put together, is not stored, and counted; the results are taken in.</summary>
		[TestMethod]
		public void AFileThatIsNoPdf_IsNotStored_ButCounted() {
			string GetFiles(string message,string fileName,out int countFilesNotStored) {
				MedLab medLab=MedLabs.GetOne(MessageParserMedLab.Process(new MessageHL7(message),fileName,false,out countFilesNotStored).Single());
				return string.Join(",",medLab.ListMedLabResults.Select(x => x.ObsID+" "+(x.DocNum>0 ? 1 : 0)));
			}
			string message=Message(Orc(),Obr("T1"),Obx("R1"),Zef("II* a picture"),Obx("R2"),Seg("ZEF",(1,"1"),(2,"no base64!")),Obx("R3"),Zef(Pdf("a"),1),Zef("b",3),Obx("R4"),Zef(Pdf("good")));
			Assert.AreEqual("R1 0,R2 0,R3 0,R4 1",GetFiles(message,"MedLabHL7/a.txt",out int countFilesNotStored));
			Assert.AreEqual(3,countFilesNotStored);
			Assert.AreEqual(1,Directory.GetFiles(Path.Combine(_atoZ,"MedLabEmbeddedFiles")).Length);
			Assert.AreEqual("T1 0",GetFiles(Message(Orc(),Obr("T1"),Obx("T1")),"MedLabHL7/a.txt",out countFilesNotStored));
			Assert.AreEqual(0,countFilesNotStored,"Of this message.");
			//Images in the database: the message is not archived, so this would be the last copy: what is no PDF is kept as it came, and of a damaged file its segments.
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			string securityLogNum=Scalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog");
			Assert.AreEqual("R1 1,R2 1,R3 1,R4 1",GetFiles(message,"",out countFilesNotStored));
			Assert.AreEqual(0,countFilesNotStored);
			List<Document> listDocuments=OpenPmsDentalBusiness.Crud.DocumentCrud.SelectMany("SELECT document.* FROM document INNER JOIN medlabresult ON medlabresult.DocNum=document.DocNum "
				+"WHERE document.RawBase64<>'' ORDER BY medlabresult.ObsID");
			CollectionAssert.AreEqual(new[] { ".bin",".txt",".txt",".pdf" },listDocuments.Select(x => x.FileName).ToList());
			List<string> listTexts=listDocuments.Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x.RawBase64))).ToList();
			Assert.AreEqual("II* a picture",listTexts[0]);
			Assert.AreEqual("ZEF|1|no base64!",listTexts[1]);
			Assert.AreEqual(Zef(Pdf("a"),1)+"\r\n"+Zef("b",3),listTexts[2]);
			Assert.AreEqual(Pdf("good"),listTexts[3]);
			List<string> listLogs=DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+securityLogNum+" ORDER BY SecurityLogNum").Rows.Cast<DataRow>().Select(x => x[0].ToString()!).ToList();
			Assert.AreEqual(3,listLogs.Count);
			for(int i=0;i<3;i++) {
				StringAssert.Contains(listLogs[i],"DocNum "+listDocuments[i].DocNum);
			}
			//With a patient the document has a name of its own.
			Patient patient=NewPatient();
			MedLab medLabOfPatient=Read(string.Join("\r",Msh(),Pid(patient.PatNum.ToString()),Orc(),Obr("T1"),Zef("II* a picture"),Zps())).Single();
			StringAssert.EndsWith(Documents.GetByNum(medLabOfPatient.ListMedLabResults.Single().DocNum).FileName,".bin");
		}

		///<summary>Bug 40: with cloud storage the PDF of a lab without a patient is put into the storage, not left on the computer that read it. The storage here is one that takes nothing.</summary>
		[TestMethod]
		public void CloudStorage_AFileThatCannotBePutThere_IsNotSaidToBeStored() {
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.DropboxAtoZ);
			MedLab medLab=MedLabs.GetOne(MessageParserMedLab.Process(new MessageHL7(Message(Orc(),Obr("T1"),Obx("R1"),Zef(Pdf("one")))),"MedLabHL7/a.txt",false,out int countFilesNotStored).Single());
			Assert.AreEqual(1,countFilesNotStored);
			Assert.AreEqual(0,medLab.ListMedLabResults.Single().DocNum);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM document WHERE PatNum=0"));
		}

		///<summary>Bug 40: a file the storage did not move keeps its document as it was; every file of the folder was moved before, and the document renamed whatever happened.</summary>
		[TestMethod]
		public void CloudStorage_AFileThatCannotBeMoved_KeepsItsDocument() {
			List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T1"),Obx("R1"),Zef(Pdf("one"))));
			Document document=Documents.GetByNum(listMedLabs[0].ListMedLabResults.Single().DocNum);
			Patient patient=NewPatient("Cloud");
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.DropboxAtoZ);
			List<string> listMessages=WindowRig.Run(() => {
				using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=listMedLabs };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
				WindowRig.Call(formMedLabEdit,"FormMedLabEdit_Load");
				formMedLabEdit.PatCur=patient;
				WindowRig.Call(formMedLabEdit,"butSave_Click");
			});
			Assert.AreEqual("0 "+document.FileName,Scalar("SELECT CONCAT(PatNum,' ',FileName) FROM document WHERE DocNum="+document.DocNum));
			Assert.IsTrue(listMessages.Any(x => x.Contains("Number of files not moved: 1")),string.Join(" | ",listMessages));
		}
		#endregion What cannot be read

		///<summary>Bug 35: as a middle tier server may be asked to.</summary>
		[TestMethod]
		public void TwoMessagesAtOnce_AreNotMixed() {
			List<string> listProblems=new List<string>();
			List<Thread> listThreads=Enumerable.Range(1,3).Select(x => new Thread(() => {
				try {
					ProcDb.Begin();
					for(int i=0;i<8;i++) {
						List<MedLab> listMedLabs=Read(Message(Orc(),Obr("T"+x+"a"),Obx("R"+x+"a"),Nte("N"+x),Orc(),Obr("T"+x+"b"),Obx("R"+x+"b"),Nte("N"+x)));
						string read=string.Join(",",listMedLabs.Select(y => y.ObsTestID+" "+string.Join("+",y.ListMedLabResults.Select(z => z.ObsID+" "+z.Note))));
						if(read!="T"+x+"a R"+x+"a N"+x+",T"+x+"b R"+x+"b N"+x) {
							throw new Exception(read);
						}
					}
				}
				catch(Exception ex) {
					lock(listProblems) {
						listProblems.Add(ex.Message);
					}
				}
			}) { IsBackground=true }).ToList();
			listThreads.ForEach(x => x.Start());
			listThreads.ForEach(x => x.Join());
			Assert.AreEqual("",string.Join(" | ",listProblems));
		}

		#region Whose lab it is
		///<summary>Bug 25: two patients with the name and birth date.</summary>
		[TestMethod]
		public void TwoPatientsWithTheNameAndBirthDate_NeitherGetsTheLab() {
			Patient patient=NewPatient();
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid()));
			Patient patientOther=NewPatient();
			Assert.AreEqual(0,GetPatNumOf(Pid()));
			Assert.AreEqual(patientOther.PatNum,GetPatNumOf(Pid(patientOther.PatNum.ToString())),"With the number.");
			Merge(patientOther,patient,DateTime.Now.AddDays(-1),PatientStatus.Patient);
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid()),"One patient, whose old chart was not archived.");
		}

		///<summary>Bug 36: a clone has the name and birth date of its original.</summary>
		[TestMethod]
		public void AClone_CountsAsItsOriginal() {
			Patient patient=NewPatient();
			Patient patientClone=Patients.CreateClone(patient);
			Patient patientCloneSecond=Patients.CreateClone(patient);
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid()));
			Assert.AreEqual(patientClone.PatNum,GetPatNumOf(Pid(patientClone.PatNum.ToString())),"The clone's own number decides.");
			DataCore.NonQ("UPDATE patient SET LName='Renamed' WHERE PatNum IN("+patient.PatNum+","+patientCloneSecond.PatNum+")");
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid()),"Only the clone has the name.");
			DataCore.NonQ("UPDATE patient SET PatStatus="+(int)PatientStatus.Archived+" WHERE PatNum="+patient.PatNum);
			Assert.AreEqual(patientClone.PatNum,GetPatNumOf(Pid()),"The original is archived.");
			NewPatient();
			Assert.AreEqual(0,GetPatNumOf(Pid()),"Another patient of that name.");
		}

		///<summary>Bug 31: the patient's number is that of a chart merged into another.</summary>
		[TestMethod]
		public void TheNumberOfAMergedChart_IsThePatientItWasMergedInto() {
			Patient patientOld=NewPatient();
			Patient patientMiddle=NewPatient("Middle");
			Patient patient=NewPatient("Married");
			Assert.AreEqual(patientOld.PatNum,GetPatNumOf(Pid(patientOld.PatNum.ToString(),"ALT2")));
			Merge(patientOld,patientMiddle,DateTime.Now.AddDays(-3));
			Assert.AreEqual(patientMiddle.PatNum,GetPatNumOf(Pid(patientOld.PatNum.ToString())));
			Merge(patientMiddle,patient,DateTime.Now.AddDays(-2));
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(patientOld.PatNum.ToString())),"Following the next merge.");
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid("","ALT2")),"By the number the laboratory was given, which the old chart had.");
			DataCore.NonQ("UPDATE patient SET PatStatus="+(int)PatientStatus.Patient+" WHERE PatNum="+patientOld.PatNum);
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(patientOld.PatNum.ToString())),"Whatever the old chart's status.");
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(patientOld.PatNum.ToString(),"ALT2")));
			Assert.AreEqual(patient.PatNum.ToString(),Scalar("SELECT IDInternal FROM oidexternal WHERE IDExternal='ALT2'"));
			//Merged in a circle, by damaged links: nobody, also when the name or the laboratory's number is somebody's, and no endless loop.
			DateTime dateTime=DateTime.Now.AddDays(-1).Date;
			Patient patientA=NewPatient("CircleA");
			Patient patientB=NewPatient("CircleB");
			Merge(patientA,patientB,dateTime);
			Merge(patientB,patientA,dateTime);
			Assert.AreEqual(0,GetPatNumOf(Pid(patientA.PatNum.ToString())));
			Assert.AreEqual(0,GetPatNumOf(Pid(patientA.PatNum.ToString(),"ALT2",name:"Married^Jane")));
			Patient patientInto=NewPatient("IntoCircle");
			Merge(patientInto,patientA,dateTime);
			Assert.AreEqual(0,GetPatNumOf(Pid(patientInto.PatNum.ToString())),"Merged into one of them.");
		}

		///<summary>Bug 31: without a merge an archived or deceased patient gets the lab, as before; a deleted one is not found.</summary>
		[TestMethod]
		public void ADeletedPatient_IsNotFound_AnArchivedOneIs() {
			foreach(PatientStatus patientStatus in new[] { PatientStatus.Archived,PatientStatus.Deceased }) {
				Patient patient=NewPatient("Kept",patientStatus);
				Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(patient.PatNum.ToString())),patientStatus.ToString());
			}
			Patient patientDeleted=NewPatient();
			Assert.AreEqual(patientDeleted.PatNum,GetPatNumOf(Pid(patientDeleted.PatNum.ToString(),"ALT3")));
			DataCore.NonQ("UPDATE patient SET PatStatus="+(int)PatientStatus.Deleted+" WHERE PatNum="+patientDeleted.PatNum);
			Assert.AreEqual(0,GetPatNumOf(Pid(patientDeleted.PatNum.ToString())));
			Assert.AreEqual(0,GetPatNumOf(Pid("","ALT3")));
			Patient patientInto=NewPatient("Into");
			Merge(patientDeleted,patientInto,DateTime.Now.AddDays(-1),PatientStatus.Deleted);
			Assert.AreEqual(patientInto.PatNum,GetPatNumOf(Pid(patientDeleted.PatNum.ToString())));
		}

		private static List<AlertItem> GetAlerts() {
			return OpenPmsDentalBusiness.Crud.AlertItemCrud.SelectMany("SELECT * FROM alertitem WHERE FormToOpen="+FORM_MED_LAB_EDIT+" ORDER BY AlertItemNum");
		}

		private static string GetMessageFor(string pid,string dateReported="202603011400") {
			MedLabReaderDbTests test=new MedLabReaderDbTests();
			return string.Join("\r",Msh(),pid,test.Orc(),test.Obr("T1",dateReported:dateReported),Obx("R1"),test.Orc(),test.Obr("T2",dateReported:dateReported),Obx("R2"),Zps());
		}

		///<summary>Bug 45: the lab goes into the chart with the number, and staff are told once for each message.</summary>
		[TestMethod]
		public void ALabForAnotherName_IsInTheChart_WithOneAlertForStaff() {
			Patient patient=NewPatient();
			string number=patient.PatNum.ToString();
			string securityLogNum=Scalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog");
			string message=GetMessageFor(Pid(number,name:"SMITHERS^JOHN"));
			List<MedLab> listMedLabs=Read(message);
			Assert.IsTrue(listMedLabs.Count==2 && listMedLabs.All(x => x.PatNum==patient.PatNum));
			AlertItem alertItem=GetAlerts().Single();
			Assert.AreEqual(listMedLabs[0].MedLabNum,alertItem.FKey);
			Assert.AreEqual(0,alertItem.UserNum,"For all.");
			Assert.AreEqual(ActionType.OpenForm | ActionType.MarkAsRead | ActionType.Delete,alertItem.Actions);
			Assert.AreEqual("A medical lab for "+patient.GetNameLF()+" has another name. Check that it belongs in this chart.",alertItem.Description);
			Assert.AreEqual("",alertItem.ItemValue,"The other name is seen in the lab.");
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM securitylog WHERE SecurityLogNum>"+securityLogNum+" AND LogText LIKE '%smithers%'"));
			//The same message again, also after a person dealt with the alert; and then another one about the same specimen.
			Read(message);
			Assert.AreEqual(1,GetAlerts().Count);
			AlertItems.Delete(alertItem.AlertItemNum);
			Read(message);
			Assert.AreEqual(0,GetAlerts().Count);
			Read(GetMessageFor(Pid(number,name:"SMITHERS^JOHN",birthdate:"19810210"),"202603021400"));
			StringAssert.Contains(GetAlerts().Single().Description," has another name and birth date. ");
			//Only one side has it.
			int count=1;
			foreach((string pid,string what) in new[] { (Pid(number,birthdate:"19810210"),"another birth date"),(Pid(number,birthdate:""),"another birth date"),(Pid(number,birthdate:"19801310"),"another birth date"),(Pid(number,name:"^"),"another name") }) {
				Read(GetMessageFor(pid));
				count++;
				Assert.AreEqual(count,GetAlerts().Count,pid);
				StringAssert.Contains(GetAlerts().Last().Description," has "+what+". ");
			}
		}

		///<summary>Bug 45: no alert when the name and birth date are the chart's but for how they are written, or a person chose the patient, or there is none.</summary>
		[TestMethod]
		public void ALabWithTheNameOfTheChart_HasNoAlert() {
			Patient patient=NewPatient();
			DataCore.NonQ("UPDATE patient SET Preferred='Lizzy' WHERE PatNum="+patient.PatNum);
			string number=patient.PatNum.ToString();
			foreach(string pid in new[] { Pid(number),Pid(number,name:_name.ToUpper()+"^JANE^M"),Pid(number,name:_name+"^JANE M"),Pid(number,name:_name+"^Jane M."),Pid(number,name:_name+"^LIZZY"),Pid() }) {
				Assert.AreEqual(patient.PatNum,GetPatNumOf(pid),pid);
			}
			Patient patientLong=PatientT.CreatePatient(lName:"O\u2019Br\u00EFen-Longbottom Featherstonehaugh",fName:"Maximiliana-Jos\u00E9phine",birthDate:_birthdate);
			foreach(string name in new[] { "O'BRIEN-LONGBOTTOM FEATHE^MAXIMILIANA-JOS","OBRIEN LONGBOTTOM-FEATHER^MAXIMILIANA JOS" }) {
				Assert.AreEqual(patientLong.PatNum,GetPatNumOf(Pid(patientLong.PatNum.ToString(),name:name)),"As long as the laboratory sends them.");
			}
			Patient patientNoBirthdate=PatientT.CreatePatient(lName:"Nodate",fName:"Jane");
			Assert.AreEqual(patientNoBirthdate.PatNum,GetPatNumOf(Pid(patientNoBirthdate.PatNum.ToString(),name:"NODATE^JANE",birthdate:"")));
			Patient patientOld=NewPatient("Maiden");
			Merge(patientOld,patient,DateTime.Now.AddDays(-1));
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(patientOld.PatNum.ToString(),name:"MAIDEN^JANE")));
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(number,name:"MAIDEN^JANE")),"The name of the chart merged into it.");
			Assert.AreEqual(0,GetPatNumOf(Pid("",name:"NOBODY^JANE")));
			MessageHL7 messageHL7=new MessageHL7(GetMessageFor(Pid("",name:"NOBODY^JANE")));
			Assert.AreEqual(patient.PatNum,MedLabs.GetOne(MessageParserMedLab.Process(messageHL7,"",false,patient).First()).PatNum,"Chosen by a person.");
			Assert.AreEqual(0,GetAlerts().Count,string.Join(" | ",GetAlerts().Select(x => x.Description)));
		}

		///<summary>Bug 45: only the charts that stand for this patient today speak for them: not one in use again since another chart was merged into it, nor what was merged into that one, nor charts in a circle.</summary>
		[TestMethod]
		public void AChartInUseAgain_OrInACircle_DoesNotSilenceTheAlert() {
			Patient patient=NewPatient();
			string number=patient.PatNum.ToString();
			Patient patientMaiden=NewPatient("Maiden");
			Merge(patientMaiden,patient,DateTime.Now.AddDays(-5));
			Assert.AreEqual(patient.PatNum,GetPatNumOf(Pid(number,name:"MAIDEN^JANE")));
			Assert.AreEqual(0,GetAlerts().Count);
			//Another chart is merged into it later: it is a patient of its own again.
			Patient patientThird=NewPatient("Third");
			Merge(patientThird,patientMaiden,DateTime.Now.AddDays(-1));
			DataCore.NonQ("UPDATE patient SET PatStatus="+(int)PatientStatus.Patient+" WHERE PatNum="+patientMaiden.PatNum);
			int count=0;
			foreach(string name in new[] { "MAIDEN^JANE","THIRD^JANE" }) {
				Assert.AreEqual(patient.PatNum,Read(GetMessageFor(Pid(number,name:name),"202603021400")).First().PatNum);
				count++;
				Assert.AreEqual(count,GetAlerts().Count,name);
				StringAssert.Contains(GetAlerts().Last().Description," has another name. ");
			}
			//Damaged links, merged into one another at one time: nobody's.
			Patient patientA=NewPatient("Circlea");
			Patient patientB=NewPatient("Circleb");
			DateTime dateTime=DateTime.Now.AddDays(-2);
			Merge(patientA,patientB,dateTime);
			Merge(patientB,patientA,dateTime);
			Assert.AreEqual("name",MedLabPatientCheck.GetDifference(new MedLabMessagePatient { LName="CIRCLEB",FName="JANE",Birthdate=_birthdate },patientA));
		}

		///<summary>Bug 45: a message is known only by the orders in the patient's chart now.</summary>
		[TestMethod]
		public void ALabThatStaffMovedAway_AndThatComesAgain_HasItsAlert() {
			Patient patient=NewPatient();
			string message=GetMessageFor(Pid(patient.PatNum.ToString(),name:"SMITHERS^JOHN"));
			Read(message);
			Read(message);
			Assert.AreEqual(1,GetAlerts().Count);
			DataCore.NonQ("UPDATE medlab SET PatNum="+NewPatient("Smithers").PatNum+" WHERE PatNum="+patient.PatNum);
			Read(message);
			Assert.AreEqual(2,GetAlerts().Count);
		}

		///<summary>Bug 46: the reading stops at the alert, or before the last order, with images in a folder (the file is not in Processed yet) or in the database (no file name at all).  The next one tells staff.</summary>
		[TestMethod]
		public void AReadingThatStopped_AndTheNextOne_TellStaff() {
			foreach(string fileName in new[] { "MedLabHL7/a.txt","" }) {
				foreach((string table,string when) in new[] { ("alertitem","BEFORE INSERT"),("medlab","BEFORE UPDATE") }) {
					Clear();
					HL7Defs.EnableInternalForTests(HL7InternalType.MedLabv2_3);
					HL7Defs.RefreshCache();
					Patient patient=NewPatient();
					string message=GetMessageFor(Pid(patient.PatNum.ToString(),name:"SMITHERS^JOHN"));
					string what=table+", file '"+fileName+"'";
					DataCore.NonQ("CREATE TRIGGER medlab_stop "+when+" ON "+table+" FOR EACH ROW "+(table=="medlab" ? "IF NEW.ObsTestID='T2' THEN " : "")+"SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='stopped'"
						+(table=="medlab" ? "; END IF" : ""));
					try {
						bool isStopped=false;
						try {
							Read(message,fileName);
						}
						catch(Exception ex) when(ex.Message.Contains("stopped")) {
							isStopped=true;
						}
						Assert.IsTrue(isStopped,what);
					}
					finally {
						DataCore.NonQ("DROP TRIGGER medlab_stop");
					}
					AlertItem? alertItemFirst=GetAlerts().LastOrDefault();//of the reading that stopped: one alert too many rather than none
					List<MedLab> listMedLabs=Read(message,fileName);
					Assert.IsTrue(listMedLabs.Count==2 && listMedLabs.All(x => x.PatNum==patient.PatNum),what);
					Assert.IsTrue(GetAlerts().Exists(x => x.FKey==listMedLabs[0].MedLabNum),what);
					Assert.AreEqual(alertItemFirst==null ? 1 : 2,GetAlerts().Count,what);
					Read(message,fileName);
					Assert.AreEqual(alertItemFirst==null ? 1 : 2,GetAlerts().Count,"Read whole before: "+what);
				}
			}
		}

		///<summary>Bug 45: the alert is for who may open the Chart, where Medical Labs is.</summary>
		[TestMethod]
		public void TheAlert_IsSeenByWhoMayOpenTheChart() {
			Read(GetMessageFor(Pid(NewPatient().PatNum.ToString(),name:"SMITHERS^JOHN")));
			long alertCategoryNum=long.Parse(Scalar("SELECT AlertCategoryNum FROM alertcategory WHERE InternalName='OdAllTypes'"));
			foreach(bool isChart in new[] { true,false }) {
				long userGroupNum=UserGroupT.CreateUserGroup("Lab alert "+Guid.NewGuid().ToString("N").Substring(0,8));
				if(isChart) {
					GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ChartModule });
				}
				GroupPermissions.RefreshCache();
				Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
				AlertSubs.Insert(new AlertSub { UserNum=userod.UserNum,ClinicNum=-1,AlertCategoryNum=alertCategoryNum });
				Assert.AreEqual(isChart ? 1 : 0,AlertItems.GetAlertsItemsForUser(userod.UserNum,0).Count(x => (int)x.FormToOpen==FORM_MED_LAB_EDIT));
			}
		}

		///<summary>Bug 45: the one-time reading of old messages raises none, and its message counts them.</summary>
		[TestMethod]
		public void TheOneTimeReading_CountsLabsForAnotherName_WithoutAlerts() {
			Patient patient=NewPatient();
			foreach(string pid in new[] { Pid(patient.PatNum.ToString(),name:"SMITHERS^JOHN"),Pid(patient.PatNum.ToString()) }) {
				MedLabs.Insert(new MedLab { PatNum=0,SpecimenID=_specimen,SpecimenIDFiller=_specimen,ObsTestID="Old",FileName=Archive(GetMessageFor(pid)) });
			}
			PrefT.UpdateBool(PrefName.MedLabReconcileDone,false);
			List<string> listMessages=OpenMedicalLabs();
			Assert.AreEqual("4",Scalar("SELECT COUNT(*) FROM medlab WHERE PatNum="+patient.PatNum));
			Assert.AreEqual(0,GetAlerts().Count);
			Assert.IsTrue(listMessages.Any(x => x.Contains("another name or birth date: 1")),string.Join(" | ",listMessages));
		}

		///<summary>Bug 45: the lab's window has the name the message gives, when it is not the patient's or there is none.</summary>
		[TestMethod]
		public void TheLabsWindow_ShowsTheNameInTheMessage() {
			string GetText(MedLab medLab,Patient? patient) {
				string text="";
				WindowRig.Run(() => {
					using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=new List<MedLab> { medLab },PatCur=patient };
					Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
					WindowRig.Call(formMedLabEdit,"FormMedLabEdit_Load");
					text=WindowRig.Get<Label>(formMedLabEdit,"labelMessagePatient").Text;
				});
				return text;
			}
			Patient patient=NewPatient();
			StringAssert.Contains(GetText(Read(string.Join("\r",Msh(),Pid(patient.PatNum.ToString(),name:"SMITHERS^JOHN"),Orc(),Obr("T1"),Obx("R1"),Zps())).Single(),patient),"SMITHERS, JOHN, 2/10/1980");
			Assert.AreEqual("",GetText(Read(string.Join("\r",Msh(),Pid(patient.PatNum.ToString()),Orc(),Obr("T1"),Obx("R1"),Zps())).Single(),patient));
			StringAssert.Contains(GetText(Read(string.Join("\r",Msh(),Pid("",name:"NOBODY^JANE"),Orc(),Obr("T1"),Obx("R1"),Zps())).Single(),null),"NOBODY, JANE, 2/10/1980");
			//The window that chooses its patient: by the user's right (PII-MASK).
			string GetBirthdate(Patient? patientChosen,string sent="19800210") {
				string birthdate="";
				WindowRig.Run(() => {
					using FormMedLabPatSelect formMedLabPatSelect=new FormMedLabPatSelect { PatientCur=patientChosen,ListMedLabs=Read(string.Join("\r",Msh(),Pid("",name:"NOBODY^JANE",birthdate:sent),Orc(),Obr("T1"),Obx("R1"),Zps())) };
					Assert.AreNotEqual(IntPtr.Zero,formMedLabPatSelect.Handle);
					WindowRig.Call(formMedLabPatSelect,"FormMedLabPatSelect_Load");
					birthdate=WindowRig.Get<OpenPmsDental.UI.GridOD>(formMedLabPatSelect,"gridPidInfo").ListGridRows.Single().Cells[1].Text;
				});
				return birthdate;
			}
			Assert.AreEqual("2/10/1980",GetBirthdate(patient));
			Assert.AreEqual("not sent",GetBirthdate(patient,sent:""));
			using TestUser testUser=new TestUser(EnumPermType.ChartModule);
			Assert.AreEqual("x/xx/xxxx",GetBirthdate(null));
			Assert.AreEqual("x/xx/xxxx (same)",GetBirthdate(patient));
			Assert.AreEqual("x/xx/xxxx (different)",GetBirthdate(patient,sent:"19810210"));
			Assert.AreEqual("not sent",GetBirthdate(patient,sent:""));
		}
		#endregion Whose lab it is

		#region The one-time reading, and Delete
		private string Archive(string message) {
			string fileName=Path.Combine("MedLabHL7","Processed",Guid.NewGuid().ToString("N")+".txt");
			Directory.CreateDirectory(Path.Combine(_atoZ,"MedLabHL7","Processed"));
			File.WriteAllText(Path.Combine(_atoZ,fileName),message);
			return fileName;
		}

		///<summary>Bug 30: the old document's file goes with it, but not one that another document names.</summary>
		[TestMethod]
		public void Reconcile_DeletesTheOldFiles_NotOneAnotherDocumentNames() {
			string message=Message(Orc(),Obr("T1"),Obx("R1"),Zef(Pdf("one")),Obx("R2"),Zef(Pdf("two")));
			string folder=Path.Combine(_atoZ,"MedLabEmbeddedFiles");
			List<long> listDocNums=Read(message,Archive(message)).Single().ListMedLabResults.Select(x => x.DocNum).ToList();
			List<string> listNamesOld=listDocNums.Select(x => Documents.GetByNum(x).FileName).ToList();
			long docNumOther=Documents.Insert(new Document { FileName=listNamesOld[1],DateCreated=DateTime.Today,Description="" });
			Assert.AreEqual(0,MedLabs.Reconcile());
			MedLab medLab=OpenPmsDentalBusiness.Crud.MedLabCrud.SelectMany("SELECT * FROM medlab").Single();
			List<string> listNames=medLab.ListMedLabResults.Select(x => Documents.GetByNum(x.DocNum).FileName).ToList();
			CollectionAssert.AreEqual(new[] { Pdf("one"),Pdf("two") },medLab.ListMedLabResults.Select(x => GetText(x.DocNum)).ToList());
			CollectionAssert.AreEquivalent(listNames.Append(listNamesOld[1]).ToList(),Directory.GetFiles(folder).Select(x => Path.GetFileName(x)).ToList());
			Assert.AreEqual(listNamesOld[1],Documents.GetByNum(docNumOther).FileName);
		}

		///<summary>Bug 30: Delete of a report, in a patient's chart.</summary>
		[TestMethod]
		public void DeleteOfAReport_KeepsAFileAnotherDocumentNames() {
			Patient patient=NewPatient();
			MedLab medLab=Read(string.Join("\r",Msh(),Pid(patient.PatNum.ToString()),Orc(),Obr("T1"),Obx("R1"),Zef(Pdf("one")),Obx("R2"),Zef(Pdf("two")),Zps())).Single();
			List<Document> listDocuments=medLab.ListMedLabResults.Select(x => Documents.GetByNum(x.DocNum)).ToList();
			string folder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
			Assert.IsTrue(listDocuments.All(x => x.PatNum==patient.PatNum && File.Exists(Path.Combine(folder,x.FileName))));
			long docNumOther=Documents.Insert(new Document { PatNum=patient.PatNum,FileName=listDocuments[1].FileName,DateCreated=DateTime.Today,Description="" });
			Assert.AreEqual(0,MedLabs.DeleteLabsAndResults(medLab));
			Assert.IsFalse(File.Exists(Path.Combine(folder,listDocuments[0].FileName)));
			Assert.IsTrue(File.Exists(Path.Combine(folder,listDocuments[1].FileName)));
			Assert.AreEqual(docNumOther.ToString(),Scalar("SELECT GROUP_CONCAT(DocNum) FROM document WHERE PatNum="+patient.PatNum));
		}

		///<summary>Bug 32: a message that is refused does not stop the reading half way; its labs stay, and it is counted.</summary>
		[TestMethod]
		public void Reconcile_AMessageBuiltWrong_KeepsItsLabs_AndTheOthersAreRead() {
			Patient patient=NewPatient();
			string messageGood=string.Join("\r",Msh(),Pid(patient.PatNum.ToString()),Orc(),Obr("T1"),Obx("R1"),Zps());
			string messageWrong=string.Join("\r",Msh(),Pid(),Orc(),Obr("T2"),Obx("R2"));
			foreach(string message in new[] { messageGood,messageWrong,messageGood }) {
				MedLabs.Insert(new MedLab { PatNum=0,SpecimenID=_specimen,SpecimenIDFiller=_specimen,ObsTestID="Old",FileName=Archive(message) });
			}
			Assert.AreEqual(1,MedLabs.Reconcile());
			Assert.AreEqual("0 Old,"+patient.PatNum+" T1,"+patient.PatNum+" T1",Scalar("SELECT GROUP_CONCAT(CONCAT(PatNum,' ',ObsTestID) ORDER BY PatNum) FROM medlab"));
		}

		///<summary>Bug 38: the image folder cannot be reached: nothing is done, and it is tried again the next time.</summary>
		[TestMethod]
		public void MedicalLabs_WithoutTheImageFolder_DoesNotCountTheOldMessagesAsRead() {
			string fileName=Archive(Message(Orc(),Obr("T1"),Obx("R1")));
			MedLab medLab=new MedLab { PatNum=0,SpecimenID=_specimen,SpecimenIDFiller=_specimen,ObsTestID="Old",FileName=fileName };
			MedLab medLabLost=new MedLab { PatNum=0,SpecimenID=_specimen,SpecimenIDFiller=_specimen,ObsTestID="Lost",FileName="MedLabHL7/gone.txt" };
			MedLabs.Insert(medLab);
			MedLabs.Insert(medLabLost);
			PrefT.UpdateBool(PrefName.MedLabReconcileDone,false);
			string folderAway=_atoZ+"_away";
			Directory.Move(_atoZ,folderAway);
			List<string> listMessages;
			try {
				listMessages=OpenMedicalLabs();
			}
			finally {
				Directory.Move(folderAway,_atoZ);
			}
			Prefs.RefreshCache();
			Assert.IsFalse(PrefC.GetBool(PrefName.MedLabReconcileDone));
			Assert.AreEqual("Old,Lost",Scalar("SELECT GROUP_CONCAT(ObsTestID ORDER BY MedLabNum) FROM medlab"));
			Assert.IsTrue(listMessages.Any(x => x.Contains("image folder")),string.Join(" | ",listMessages));
			//The folder is back: one message is read, the other one's file is missing, which counts as failed.
			listMessages=OpenMedicalLabs();
			Prefs.RefreshCache();
			Assert.IsTrue(PrefC.GetBool(PrefName.MedLabReconcileDone));
			Assert.AreEqual("Lost,T1",Scalar("SELECT GROUP_CONCAT(ObsTestID ORDER BY ObsTestID) FROM medlab"));
			Assert.IsTrue(listMessages.Any(x => x.Contains("Number failed: 1")),string.Join(" | ",listMessages));
		}

		///<summary>Opens Medical Labs and answers its question about the old messages with Yes.</summary>
		private static List<string> OpenMedicalLabs() {
			return WindowRig.Run(() => {
				using FormMedLabs formMedLabs=new FormMedLabs();
				Assert.AreNotEqual(IntPtr.Zero,formMedLabs.Handle);
				WindowRig.Call(formMedLabs,"FormMedLabs_Load");
			},form => {
				System.Windows.Forms.Button? button=GetButtons(form).FirstOrDefault(x => x.Text.Replace("&","")=="Yes");
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
		}

		private static IEnumerable<System.Windows.Forms.Button> GetButtons(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetButtons(x)).Concat(control.Controls.OfType<System.Windows.Forms.Button>());
		}
		#endregion The one-time reading, and Delete
	}
}
