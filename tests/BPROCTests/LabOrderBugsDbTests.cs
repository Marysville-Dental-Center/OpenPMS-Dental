// Lab orders and medical labs in the program's own database code (docs/specs/api-chart-clinical.md, section 9, bugs 68 to 74, 91 and 93): whose order an import marks, a new order
// deleted in its window, a new result that took the notes of other orders, an order number two orders would share, an order that an import moves to another chart, old messages that
// cannot be read again, and a medical lab without results. The windows are driven (WindowRig) on this run's scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using FileAtoZ=OpenPmsDentalBusiness.FileIO.FileAtoZ;

namespace BPROCTests {
	[TestClass]
	public class LabOrderBugsDbTests {
		private readonly string _root="1.2.3."+Guid.NewGuid().ToString("N");

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static Patient NewPatient(string lName="Sample") {
			return PatientT.CreatePatient(suffix:"Lab",lName:lName,fName:"Jane");
		}

		private EhrLab MakeLab(long patNum,string placerOrderNum,string usiText="Glucose") {
			return new EhrLab { PatNum=patNum,PlacerOrderNum=placerOrderNum,PlacerOrderUniversalID=_root,UsiText=usiText,ResultDateTime="20260301100000-0800" };
		}

		private List<EhrLab> GetStored() {
			return DataCore.GetTable("SELECT EhrLabNum FROM ehrlab WHERE PlacerOrderUniversalID='"+_root+"' ORDER BY EhrLabNum").Rows.Cast<System.Data.DataRow>()
				.Select(x => EhrLabs.GetOne(Convert.ToInt64(x[0]))).ToList();
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		///<summary>Bug 68: the order that was imported, not one of the window's list.</summary>
		[TestMethod]
		public void Import_ByAProviderWithAKey_MarksTheImportedOrder() {
			Patient patient=NewPatient();
			string name="Key"+Guid.NewGuid().ToString("N").Substring(0,8);
			long provNum=ProviderT.CreateProvider(name,"Jane",name);
			Providers.RefreshCache();
			EhrProvKeys.Insert(new EhrProvKey { LName=name,FName="Jane",YearValue=26,ProvKey="TEST",Notes="" });
			long provNumOld=Security.CurUser.ProvNum;
			Security.CurUser.ProvNum=provNum;
			try {
				WindowRig.Run(() => {
					using FormEhrLabOrders formEhrLabOrders=new FormEhrLabOrders { PatCur=patient };
					Assert.AreNotEqual(IntPtr.Zero,formEhrLabOrders.Handle);
					WindowRig.Call(formEhrLabOrders,"FormEhrLabOrders_Load");
					typeof(FormEhrLabOrders).GetMethod("ImportLabs",BindingFlags.Instance|BindingFlags.NonPublic)!
						.Invoke(formEhrLabOrders,new object[] { new List<EhrLab> { MakeLab(patient.PatNum,"M1") } });
				});
			}
			finally {
				Security.CurUser.ProvNum=provNumOld;
			}
			Assert.IsTrue(GetStored().Single().IsCpoe);
		}

		///<summary>Bug 69: Delete in the window of a new order.</summary>
		[TestMethod]
		public void NewOrder_DeletedInItsWindow_IsNeitherStoredNorCounted() {
			Patient patient=NewPatient();
			WindowRig.Run(() => {
				using FormEhrLabOrders formEhrLabOrders=new FormEhrLabOrders { PatCur=patient };
				Assert.AreNotEqual(IntPtr.Zero,formEhrLabOrders.Handle);
				WindowRig.Call(formEhrLabOrders,"FormEhrLabOrders_Load");
				WindowRig.Call(formEhrLabOrders,"butAdd_Click");
			},form => {
				if(form is FormEhrLabOrderEdit2014) {
					form.BeginInvoke(new Action(() => WindowRig.Call(form,"butDelete_Click")));
				}
				else {//the question
					form.BeginInvoke(new Action(() => ((Button)form.Controls.Find("butOK",true).Single()).PerformClick()));
				}
				return true;
			});
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM ehrlab WHERE PatNum="+patient.PatNum));
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM ehrmeasureevent WHERE PatNum="+patient.PatNum));
		}

		///<summary>Delete in the window of one result of a stored order: it asked, and the result stayed.</summary>
		[TestMethod]
		public void AResult_DeletedInItsWindow_IsGoneFromTheOrder() {
			EhrLab ehrLab=MakeLab(NewPatient().PatNum,"D1");
			ehrLab.ListEhrLabResults=new[] { "Glucose","Sodium" }.Select(x => new EhrLabResult { ObservationIdentifierID=x,ObservationIdentifierText=x }).ToList();
			ehrLab=EhrLabs.SaveToDB(ehrLab);
			WindowRig.Run(() => {
				using FormEhrLabOrderEdit2014 formEhrLabOrderEdit2014=new FormEhrLabOrderEdit2014 { EhrLabCur=ehrLab };
				WindowRig.CallThis(formEhrLabOrderEdit2014,"gridMain_CellDoubleClick",formEhrLabOrderEdit2014,new OpenPmsDental.UI.ODGridClickEventArgs(0,0,MouseButtons.Left));
			},form => {
				if(form is FormEhrLabResultEdit2014) {
					form.BeginInvoke(new Action(() => WindowRig.Call(form,"butDelete_Click")));
				}
				else {//the question
					form.BeginInvoke(new Action(() => ((Button)form.Controls.Find("butYes",true).Concat(form.Controls.Find("butOK",true)).First()).PerformClick()));
				}
				return true;
			});
			Assert.AreEqual("Sodium",ehrLab.ListEhrLabResults.Single().ObservationIdentifierID);
			EhrLabs.SaveToDB(ehrLab);
			Assert.AreEqual("Sodium",GetStored().Single().ListEhrLabResults.Single().ObservationIdentifierID);
		}

		///<summary>The specimens of the order that saving returns keep the order's number, and have their own as their key; so do the ones saved again from it.</summary>
		[TestMethod]
		public void SavedOrder_ItsSpecimens_KeepTheOrdersNumber() {
			EhrLab ehrLab=MakeLab(NewPatient().PatNum,"A5");
			ehrLab.ListEhrLabSpecimens=new[] { "Blood","Urine" }.Select(x => new EhrLabSpecimen { SpecimenTypeText=x,
				ListEhrLabSpecimenCondition=new List<EhrLabSpecimenCondition> { new EhrLabSpecimenCondition { SpecimenConditionText=x+" clotted" } },
				ListEhrLabSpecimenRejectReason=new List<EhrLabSpecimenRejectReason>() }).ToList();
			for(int i=0;i<2;i++) {
				ehrLab=EhrLabs.SaveToDB(ehrLab);
				List<EhrLabSpecimen> listEhrLabSpecimensStored=EhrLabSpecimens.GetForLab(ehrLab.EhrLabNum).OrderBy(x => x.EhrLabSpecimenNum).ToList();
				CollectionAssert.AreEqual(new[] { "Blood","Urine" },listEhrLabSpecimensStored.Select(x => x.SpecimenTypeText).ToList());
				CollectionAssert.AreEqual(listEhrLabSpecimensStored.Select(x => x.EhrLabSpecimenNum).ToList(),ehrLab.ListEhrLabSpecimens.Select(x => x.EhrLabSpecimenNum).ToList());
				Assert.IsTrue(ehrLab.ListEhrLabSpecimens.All(x => x.EhrLabNum==ehrLab.EhrLabNum),"The order's number, not the specimen's.");
				CollectionAssert.AreEqual(new[] { "Blood clotted","Urine clotted" },
					listEhrLabSpecimensStored.Select(x => EhrLabSpecimenConditions.GetForEhrLabSpecimen(x.EhrLabSpecimenNum).Single().SpecimenConditionText).ToList());
			}
		}

		///<summary>SILENT-READS: a database that can't say which number is next gives none. Before, it was 1.</summary>
		[TestMethod]
		public void TheNextNumber_WhenTheDatabaseFails_IsNotOne() {
			DataCore.NonQ("RENAME TABLE ehrlab TO ehrlab_notstored");
			try {
				Exception? exception=null;
				try {
					EhrLabs.GetNextOrderNum();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception);
			}
			finally {
				DataCore.NonQ("RENAME TABLE ehrlab_notstored TO ehrlab");
			}
			Assert.IsTrue(EhrLabs.GetNextOrderNum()>0);
		}

		///<summary>Bug 70: the next number is another order's already.</summary>
		[TestMethod]
		public void NewOrder_ItsNumberIsAnothers_TakesTheNext() {
			long patNum=NewPatient().PatNum;
			long patNumOther=NewPatient().PatNum;
			long numberNext=EhrLabs.GetNextOrderNum()+1;//what the new order gets once this one is stored
			EhrLab ehrLabOther=EhrLabs.SaveToDB(MakeLab(patNumOther,numberNext.ToString(),"Other"));
			Assert.AreEqual(numberNext,EhrLabs.GetNextOrderNum());
			EhrLab ehrLab=EhrLabs.SaveWindow(MakeLab(patNum,""),isNew:true,isAutoOrderNumber:true);
			Assert.AreNotEqual(ehrLabOther.EhrLabNum,ehrLab.EhrLabNum);
			Assert.AreEqual((numberNext+1).ToString(),ehrLab.PlacerOrderNum);
			CollectionAssert.AreEqual(new[] { patNumOther+" Other",patNum+" Glucose" },GetStored().Select(x => x.PatNum+" "+x.UsiText).ToList());
		}

		///<summary>Bug 70: a number typed in, for a new order and for a stored one.</summary>
		[TestMethod]
		public void AnOrder_WithTheNumberOfAnother_IsRefused_AndBothStay() {
			long patNum=NewPatient().PatNum;
			EhrLabs.SaveToDB(MakeLab(patNum,"A1","First"));
			EhrLab ehrLabSecond=EhrLabs.SaveWindow(MakeLab(patNum,"A2","Second"),isNew:true,isAutoOrderNumber:false);
			Assert.Throws<ODException>(() => EhrLabs.SaveWindow(MakeLab(patNum,"A1","Third"),isNew:true,isAutoOrderNumber:false));
			EhrLab ehrLabFiller=new EhrLab { PatNum=patNum,FillerOrderNum="A2",FillerOrderUniversalID=_root,UsiText="Fourth" };
			Assert.Throws<ODException>(() => EhrLabs.SaveWindow(ehrLabFiller,isNew:true,isAutoOrderNumber:false),"As its filler number.");
			ehrLabSecond.PlacerOrderNum="A1";
			Assert.Throws<ODException>(() => EhrLabs.SaveWindow(ehrLabSecond,isNew:false,isAutoOrderNumber:false));
			CollectionAssert.AreEqual(new[] { "A1 First","A2 Second" },GetStored().Select(x => x.PlacerOrderNum+" "+x.UsiText).ToList());
			ehrLabSecond.PlacerOrderNum="A3";
			ehrLabSecond.ListEhrLabNotes=new List<EhrLabNote> { new EhrLabNote { Comments="Fasting" } };
			EhrLabs.SaveWindow(ehrLabSecond,isNew:false,isAutoOrderNumber:false);
			Assert.AreEqual("A1 First,A3 Second",string.Join(",",GetStored().Select(x => x.PlacerOrderNum+" "+x.UsiText)));
			Assert.AreEqual("Fasting",EhrLabNotes.GetForLab(ehrLabSecond.EhrLabNum).Single().Comments);
		}

		///<summary>Bug 70: the window says whose order has the number, and stays open.</summary>
		[TestMethod]
		public void NewOrder_WithATypedNumberOfAnother_ItsWindowNamesThatOrder() {
			string name="Taken"+Guid.NewGuid().ToString("N").Substring(0,8);
			EhrLabs.SaveToDB(MakeLab(NewPatient(name).PatNum,"A9","Lipids"));
			List<string> listMessages=WindowRig.Run(() => {
				using FormEhrLabOrderEdit2014 formEhrLabOrderEdit=new FormEhrLabOrderEdit2014 { EhrLabCur=MakeLab(NewPatient().PatNum,"A9"),IsNew=true };
				Assert.AreEqual(true,typeof(FormEhrLabOrderEdit2014).GetMethod("ShowNumberTaken",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formEhrLabOrderEdit,null));
				Assert.AreEqual(DialogResult.None,formEhrLabOrderEdit.DialogResult);
			});
			StringAssert.Contains(listMessages.Single(),"A9, Lipids, in the chart of "+name);
		}

		///<summary>Bug 70: several computers at the same moment.</summary>
		[TestMethod]
		public void NewOrders_SavedAtTheSameMoment_AreAllStored_EachWithItsNumber() {
			long patNum=NewPatient().PatNum;
			const int COUNT=6;
			Exception? exception=null;
			using(Barrier barrier=new Barrier(COUNT)) {
				List<Thread> listThreads=Enumerable.Range(0,COUNT).Select(x => new Thread(() => {
					try {
						ProcDb.Begin();
						EhrLab ehrLab=MakeLab(patNum,"","Order "+x);
						barrier.SignalAndWait();
						EhrLabs.SaveWindow(ehrLab,isNew:true,isAutoOrderNumber:true);
					}
					catch(Exception ex) {
						exception=ex;
					}
				}) { IsBackground=true }).ToList();
				listThreads.ForEach(x => x.Start());
				listThreads.ForEach(x => x.Join());
			}
			Assert.IsNull(exception,exception?.ToString());
			List<EhrLab> listEhrLabs=GetStored();
			CollectionAssert.AreEquivalent(Enumerable.Range(0,COUNT).Select(x => "Order "+x).ToList(),listEhrLabs.Select(x => x.UsiText).ToList());
			Assert.AreEqual(COUNT,listEhrLabs.Select(x => x.PlacerOrderNum).Distinct().Count());
		}

		///<summary>Bug 71: a message with the number of another patient's order takes the order along, and says so.</summary>
		[TestMethod]
		public void Import_ThatMovesAnOrder_IsLoggedForBothPatients_AndNamedInTheWindow() {
			string name="Moved"+Guid.NewGuid().ToString("N").Substring(0,8);
			Patient patientFrom=NewPatient(name);
			Patient patient=NewPatient();
			long ehrLabNum=EhrLabs.SaveToDB(MakeLab(patientFrom.PatNum,"A7")).EhrLabNum;
			List<long> listDocNums=Enumerable.Range(0,2).Select(x => Documents.Insert(new Document { PatNum=patientFrom.PatNum,DateCreated=DateTime.Today,FileName=x+".jpg",Description="" })).ToList();
			EhrLabImages.InsertAllForLabNum(ehrLabNum,false,listDocNums,false,new List<long>());
			string securityLogNum=Scalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog");
			List<string> listMessages=new List<string>();
			void Import(Patient patientChosen) {
				listMessages=WindowRig.Run(() => {
					using FormEhrLabOrderImport formEhrLabOrderImport=new FormEhrLabOrderImport { PatCur=patientChosen };
					Assert.AreNotEqual(IntPtr.Zero,formEhrLabOrderImport.Handle);
					WindowRig.Set(formEhrLabOrderImport,"ListEhrLabs",new List<EhrLab> { MakeLab(patientChosen.PatNum,"A7") });
					WindowRig.Call(formEhrLabOrderImport,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formEhrLabOrderImport.DialogResult);
				});
			}
			string GetLogs() {
				return string.Join("|",DataCore.GetTable("SELECT PatNum,LogText FROM securitylog WHERE SecurityLogNum>"+securityLogNum+" ORDER BY PatNum").Rows.Cast<System.Data.DataRow>()
					.Select(x => x["PatNum"]+": "+x["LogText"]));
			}
			Import(patientFrom);
			Assert.AreEqual("",GetLogs(),"Its own patient's.");
			Assert.AreEqual(0,listMessages.Count);
			Import(patient);
			Assert.AreEqual(patient.PatNum,GetStored().Single().PatNum);
			Assert.AreEqual(patientFrom.PatNum+": Lab order A7 moved to patient #"+patient.PatNum+" by an imported lab message.|"
				+patient.PatNum+": Lab order A7 moved from patient #"+patientFrom.PatNum+" by an imported lab message.",GetLogs());
			StringAssert.Contains(listMessages.Single(),name,"The name for staff, in the window alone.");
			StringAssert.Contains(listMessages.Single(),"A7");
			StringAssert.Contains(listMessages.Single(),"stayed in the old chart: 2.");
			Assert.IsTrue(listDocNums.All(x => Documents.GetByNum(x).PatNum==patientFrom.PatNum),"The images are not moved.");
		}

		///<summary>Another patient's order with a note of its own, which belongs to no result.</summary>
		private void AddOrderWithANote() {
			EhrLab ehrLab=MakeLab(NewPatient().PatNum,"N1");
			ehrLab.ListEhrLabNotes=new List<EhrLabNote> { new EhrLabNote { Comments="Fasting" } };
			EhrLabs.SaveToDB(ehrLab);
			Assert.AreEqual("Fasting",EhrLabNotes.GetForLab(ehrLab.EhrLabNum).Single().Comments);
		}

		private static string GetNotesOfResults(long ehrLabNum) {
			return string.Join(",",EhrLabResults.GetForLab(ehrLabNum).Select(x => x.ObservationIdentifierText+": "+string.Join("/",EhrLabNotes.GetForLabResult(x.EhrLabResultNum).Select(y => y.Comments))));
		}

		///<summary>Bug 91: a result has no number before it is saved, and 0 is on every note that belongs to an order, whoever's.</summary>
		[TestMethod]
		public void Import_ANewResult_HasItsOwnNotesOnly_NotThoseOfOtherOrders() {
			AddOrderWithANote();
			string message=string.Join("\r\n",
				"MSH|^~\\&|Lab|Example Laboratory|||20260302110000-0800||ORU^R01^ORU_R01|1|T|2.5.1|||||||||2.16.840.1.113883.9.17",
				"PID|1||100^^^Trial&"+_root+".9&ISO||Example^Robin",
				"ORC|RE|N2^Trial^"+_root+"^ISO|F2^Lab^"+_root+"^ISO|||||||||57422^Example^Kim^^^^^^NPI&2.16.840.1.113883.4.6&ISO^L^^^NPI",
				"OBR|1||F2^Lab^"+_root+"^ISO|2345-7^Glucose^LN|||20260302090000-0800|||||||||||||||20260302100000-0800|||F",
				"OBX|1|NM|2345-7^Glucose^LN||95|mg/dL^^UCUM|70-105||||F",
				"OBX|2|NM|2823-3^Potassium^LN||4|mmol/L^^UCUM|3-5||||F",
				"NTE|1||Seen twice",
				"SPM|1|||119364003^Serum^SCT|||||||||||||20260302090000-0800");
			EhrLab ehrLab=EhrLabs.ProcessHl7Message(message,NewPatient(),true).Single();
			EhrLabs.SaveToDB(ehrLab);
			Assert.AreEqual("Glucose: ,Potassium: Seen twice",GetNotesOfResults(ehrLab.EhrLabNum));
		}

		///<summary>Bug 91: the window of a new result showed the notes, and the order stored them.</summary>
		[TestMethod]
		public void AResultTypedByHand_ShowsAndStoresNoNoteOfOtherOrders() {
			AddOrderWithANote();
			EhrLabResult ehrLabResult=new EhrLabResult { IsNew=true,ObservationIdentifierText="Glucose" };
			WindowRig.Run(() => {
				using FormEhrLabResultEdit2014 formEhrLabResultEdit=new FormEhrLabResultEdit2014 { EhrLabResultCur=ehrLabResult };
				Assert.AreNotEqual(IntPtr.Zero,formEhrLabResultEdit.Handle);
				WindowRig.Call(formEhrLabResultEdit,"FormLabResultEdit_Load");
				Assert.AreEqual(0,WindowRig.Get<OpenPmsDental.UI.GridOD>(formEhrLabResultEdit,"gridNotes").ListGridRows.Count);
			});
			ehrLabResult.ListEhrLabResultNotes.Add(new EhrLabNote { Comments="Typed" });
			EhrLab ehrLab=MakeLab(NewPatient().PatNum,"N3");
			ehrLab.ListEhrLabResults=new List<EhrLabResult> { ehrLabResult };
			EhrLabs.SaveWindow(ehrLab,isNew:true,isAutoOrderNumber:false);
			Assert.AreEqual("Glucose: Typed",GetNotesOfResults(ehrLab.EhrLabNum));
		}

		///<summary>Bug 91: whoever asks.</summary>
		[TestMethod]
		public void NoResult_HasNoNotes() {
			AddOrderWithANote();
			Assert.AreEqual(0,EhrLabNotes.GetForLabResult(0).Count+EhrLabNotes.GetForLabResult(-1).Count);
		}

		///<summary>Bug 72: labs without a patient whose message cannot be read again.</summary>
		[TestMethod]
		public void Reconcile_AMessageThatCannotBeRead_KeepsItsLab() {
			string folder=Path.Combine(Path.GetTempPath(),"bproc_reconcile_"+Guid.NewGuid().ToString("N"));//an image folder that is there, without the message
			Directory.CreateDirectory(Path.Combine(folder,"A"));
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,folder);
			MedLab medLab=new MedLab { PatNum=0,SpecimenID=_root,SpecimenIDFiller=_root,FileName="NoSuchFolder\\"+Guid.NewGuid().ToString("N")+".txt",ObsTestDescript="Glucose" };
			MedLabs.Insert(medLab);
			MedLabResults.Insert(new MedLabResult { MedLabNum=medLab.MedLabNum,ObsValue="95" });
			try {
				Assert.IsTrue(MedLabs.Reconcile()>=1);
			}
			finally {
				PrefT.RevertPrefChanges();
				Directory.Delete(folder,true);
			}
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM medlab WHERE MedLabNum="+medLab.MedLabNum));
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM medlabresult WHERE MedLabNum="+medLab.MedLabNum));
		}

		///<summary>Bug 74: a stored file name that leaves the image folder is no message: it is not read, and its lab stays.</summary>
		[TestMethod]
		public void AMessageOutsideTheImageFolder_IsNotRead() {
			string folder=Path.Combine(Path.GetTempPath(),"opms-medlab-"+Guid.NewGuid().ToString("N"));
			string folderImages=Path.Combine(folder,"Images");
			Directory.CreateDirectory(Path.Combine(folderImages,"MedLabHL7"));
			Directory.CreateDirectory(folderImages+"Other");
			File.WriteAllText(Path.Combine(folderImages,"MedLabHL7","in.txt"),"inside");
			File.WriteAllText(Path.Combine(folder,"out.txt"),"outside");
			File.WriteAllText(Path.Combine(folderImages+"Other","out.txt"),"outside");
			string? folderWas=FileAtoZ.LocalAtoZpath;
			try {
				PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
				FileAtoZ.LocalAtoZpath=folderImages;
				Assert.AreEqual("inside",MedLabs.ReadMessage("MedLabHL7\\in.txt")+MedLabs.ReadMessage("MedLabHL7/../MedLabHL7/in.txt").Substring(6));
				foreach(string fileName in new[] { "..\\out.txt","MedLabHL7/../../out.txt","..\\ImagesOther\\out.txt",Path.Combine(folder,"out.txt"),"\\\\server.example.com\\share\\out.txt","" }) {
					Assert.ThrowsExactly<IOException>(() => MedLabs.ReadMessage(fileName),fileName);
					Assert.IsNull(MedLabs.GetMessagePath(fileName),fileName);
				}
				MedLab medLab=new MedLab { PatNum=0,SpecimenID=_root,SpecimenIDFiller=_root,FileName="..\\out.txt",ObsTestDescript="Glucose" };
				MedLabs.Insert(medLab);
				Assert.IsTrue(MedLabs.Reconcile()>=1);
				Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM medlab WHERE MedLabNum="+medLab.MedLabNum));
				List<string> listMessages=WindowRig.Run(() => {
					using FormMedLabHL7MsgText formMedLabHL7MsgText=new FormMedLabHL7MsgText { ListFileNamesDatesMod=new List<string[]> { new[] { "","","..\\out.txt" } } };
					Assert.AreNotEqual(IntPtr.Zero,formMedLabHL7MsgText.Handle);
					WindowRig.Call(formMedLabHL7MsgText,"FormMedLabHL7MsgText_Load");
				});
				StringAssert.Contains(listMessages.Single(),"The selected file could not be read.");
			}
			finally {
				FileAtoZ.LocalAtoZpath=folderWas;
				PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
				Directory.Delete(folder,recursive:true);
			}
		}

		///<summary>Bug 93: a medical lab and a result that came without a status were shown as Corrected, which no laboratory said, and another provider stored that.</summary>
		[TestMethod]
		public void MedLab_WithoutAStatus_IsShownWithoutOne_AndStaysSo() {
			Patient patient=NewPatient();
			string InsertLab(string specimenID,string status) {
				MedLab medLab=new MedLab { PatNum=patient.PatNum,SpecimenID=specimenID,SpecimenIDFiller=_root,ObsTestDescript="Glucose",DateTimeReported=DateTime.Today };
				MedLabs.Insert(medLab);
				MedLabResults.Insert(new MedLabResult { MedLabNum=medLab.MedLabNum,ObsID="R1",ObsText="Glucose",ObsValue="90",Note="" });
				DataCore.NonQ("UPDATE medlab SET ResultStatus='"+status+"',ActionCode='' WHERE MedLabNum="+medLab.MedLabNum);
				DataCore.NonQ("UPDATE medlabresult SET ResultStatus='"+status+"' WHERE MedLabNum="+medLab.MedLabNum);
				return medLab.MedLabNum.ToString();
			}
			string medLabNum=InsertLab("S1","");
			InsertLab("S2","C");
			InsertLab("S3","F");
			WindowRig.Run(() => {
				using FormMedLabs formMedLabs=new FormMedLabs { PatientCur=patient };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabs.Handle);
				WindowRig.Call(formMedLabs,"FormMedLabs_Load");
				CollectionAssert.AreEquivalent(new[] { "S1: ","S2: Corrected","S3: Final" },WindowRig.Get<OpenPmsDental.UI.GridOD>(formMedLabs,"gridMain").ListGridRows
					.Select(x => x.Cells[5].Text+": "+x.Cells[2].Text).ToList());
				foreach((string specimenID,string shown) in new[] { ("S1",""),("S2","Corrected") }) {
					MedLab medLab=MedLabs.GetForPatAndSpecimen(patient.PatNum,specimenID,_root).Single();
					using FormMedLabResultHist formMedLabResultHist=new FormMedLabResultHist { PatientCur=patient,MedLabResultCur=MedLabResults.GetForLab(medLab.MedLabNum).Single() };
					Assert.AreNotEqual(IntPtr.Zero,formMedLabResultHist.Handle);
					WindowRig.Call(formMedLabResultHist,"FormMedLabResultHist_Load");
					Assert.AreEqual(shown,WindowRig.Get<OpenPmsDental.UI.GridOD>(formMedLabResultHist,"gridResultHist").ListGridRows.Single().Cells[5].Text);
				}
			});
			MedLab medLabStored=MedLabs.GetOne(Convert.ToInt64(medLabNum));
			MedLabs.SetOrderingProvider(medLabStored,new Provider { ProvNum=5,LName="Sample",FName="Alex",NationalProvID="1234567893" });
			Assert.AreEqual(",,5,5,Sample,Alex,1234567893",Scalar("SELECT CONCAT_WS(',',ResultStatus,ActionCode,ProvNum,OrderingProvLocalID,OrderingProvLName,OrderingProvFName,OrderingProvNPI) FROM medlab WHERE MedLabNum="
				+medLabNum),"What the laboratory did not send is not made up.");
		}

		///<summary>Bug 73: a lab that has no result yet; the facility of another lab stays.</summary>
		[TestMethod]
		public void MedLab_WithoutResults_CanBeDeleted() {
			long patNum=NewPatient().PatNum;
			MedLab medLab=new MedLab { PatNum=patNum,SpecimenID=_root,SpecimenIDFiller=_root };
			MedLabs.Insert(medLab);
			MedLabFacAttaches.Insert(new MedLabFacAttach { MedLabNum=medLab.MedLabNum,MedLabFacilityNum=1 });
			long medLabNumOther=medLab.MedLabNum+1000;
			MedLabFacAttaches.Insert(new MedLabFacAttach { MedLabNum=medLabNumOther,MedLabFacilityNum=1 });
			Assert.AreEqual(0,MedLabs.DeleteLabsAndResults(medLab));
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM medlab WHERE MedLabNum="+medLab.MedLabNum));
			Assert.AreEqual("0,1",Scalar("SELECT CONCAT(SUM(MedLabNum="+medLab.MedLabNum+"),',',SUM(MedLabNum="+medLabNumOther+")) FROM medlabfacattach"));
		}
	}
}
