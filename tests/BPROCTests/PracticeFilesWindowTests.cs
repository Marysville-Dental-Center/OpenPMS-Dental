// READS-FILES (docs/specs/api-practice-files.md): three faults of the program's own way with the practice's files, without the API: a letter's data file was one for all computers and stayed in the
// shared folder; a claim form's background was left out when its name ended in another way than .jpg, .gif or .emf; and a sheet on the screen had the practice's picture where the clinic has its own.
// The windows are never shown. A scratch database and a scratch folder; synthetic data only.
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
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using UnitTestsCore;
using FileAtoZ=OpenPmsDentalBusiness.FileIO.FileAtoZ;

namespace BPROCTests {
	[TestClass]
	public class PracticeFilesWindowTests {
		private string _folder="";
		private string _letters="";
		private long _clinicNumWas;
		///<summary>The clinic that a test made, 0 for none.</summary>
		private long _clinicNumOwn;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			ApiRouting.FuncIsRoutedOverride=x => false;
			_clinicNumWas=Clinics.ClinicNum;
			_folder=Path.Combine(Path.GetTempPath(),"bproc_files_"+Guid.NewGuid().ToString("N"));
			_letters=Path.Combine(_folder,"Letters");
			Directory.CreateDirectory(_letters);
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.LetterMergePath,_letters);
			FileAtoZ.LocalAtoZpath=_folder;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			if(ProcDb.SkipReason!=null) {
				return;
			}
			FileAtoZ.LocalAtoZpath=null;
			SetClinicNum(_clinicNumWas);
			if(_clinicNumOwn!=0) {
				DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum="+POut.Long(_clinicNumOwn));
				Clinics.RefreshCache();
				_clinicNumOwn=0;
			}
			PrefT.RevertPrefChanges();
			Directory.Delete(_folder,true);
		}

		private static void WritePicture(string path,Color color,ImageFormat imageFormat) {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			using Bitmap bitmap=new Bitmap(60,40);
			bitmap.SetResolution(100,100);
			using(Graphics graphics=Graphics.FromImage(bitmap)) {
				graphics.Clear(color);
			}
			bitmap.Save(path,imageFormat);
		}

		///<summary>The clinic chosen in the main window.</summary>
		private static void SetClinicNum(long clinicNum) {
			typeof(Clinics).GetField("_clinicNum",BindingFlags.Static|BindingFlags.NonPublic)!.SetValue(null,clinicNum);
		}

		private static bool IsAbout(Color expected,Color actual) {
			return Math.Abs(expected.R-actual.R)<12 && Math.Abs(expected.G-actual.G)<12 && Math.Abs(expected.B-actual.B)<12;
		}

		///<summary>Two windows stand for two computers. Each has the data of its own patient, and nothing is left when they are closed.</summary>
		[TestMethod]
		public void LetterData_IsOfOneMerge_AndIsDeletedAfterwards() {
			LetterMerge letterMerge=new LetterMerge { Description="Sample letter",TemplateName="sample.doc",DataFileName="sample.txt",Category=0 };
			LetterMerges.Insert(letterMerge);
			try {
				LetterMergeFields.Insert(new LetterMergeField { LetterMergeNum=letterMerge.LetterMergeNum,FieldName="FName" });
				LetterMergeFields.RefreshCache();
				string root=Path.Combine(_folder,"Work");
				List<string> listMessages=WindowRig.Run(() => {
					FormLetterMerges MakeWindow(string fName) {
						FormLetterMerges formLetterMerges=new FormLetterMerges(PatientT.CreatePatient(lName:"Sample",fName:fName));
						WindowRig.Set(formLetterMerges,"_rootFiles",root);
						WindowRig.Set(formLetterMerges,"_listLetterMergesForCat",new List<LetterMerge> { letterMerge });
						OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(formLetterMerges,"listLetters");
						listBox.Items.Add(letterMerge.Description);
						listBox.SelectedIndex=0;
						WindowRig.Call(formLetterMerges,"CreateData");
						return formLetterMerges;
					}
					using FormLetterMerges formOne=MakeWindow("Jane");
					using FormLetterMerges formTwo=MakeWindow("John");
					string pathOne=WindowRig.Get<LetterMergeFiles>(formOne,"_letterMergeFilesData").DataPath;
					string pathTwo=WindowRig.Get<LetterMergeFiles>(formTwo,"_letterMergeFilesData").DataPath;
					Assert.AreEqual("FName\r\nJane\r\n",File.ReadAllText(pathOne));
					Assert.AreEqual("FName\r\nJohn\r\n",File.ReadAllText(pathTwo));
					Assert.AreEqual(0,Directory.GetFiles(_letters).Length,"nothing in the shared folder");
					MethodInfo methodInfo=typeof(FormLetterMerges).GetMethod("FormLetterMerges_Closing",BindingFlags.Instance|BindingFlags.NonPublic)!;
					methodInfo.Invoke(formOne,new object?[] { null,new System.ComponentModel.CancelEventArgs() });
					Assert.IsFalse(File.Exists(pathOne));
					Assert.IsTrue(File.Exists(pathTwo),"the other's is left alone");
					methodInfo.Invoke(formTwo,new object?[] { null,new System.ComponentModel.CancelEventArgs() });
					Assert.AreEqual(0,Directory.GetFileSystemEntries(root).Length);
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			}
			finally {
				DataCore.NonQ("DELETE FROM lettermergefield WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum));
				DataCore.NonQ("DELETE FROM lettermerge WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum));
				LetterMergeFields.RefreshCache();
			}
		}

		#region Word refuses
		///<summary>Stands for Word (late bound). MethodThatFails: the call at which it answers with an error, as Word does with a file that is open elsewhere, or when it is closed meanwhile.</summary>
		public class FakeWord {
			public string MethodThatFails="";
			public List<string> ListCalls=new List<string>();
			public object DisplayAlerts=0;
			public int WindowState=0;
			public int Destination=0;
			public bool Saved=false;
			public FakeWord Documents => this;
			public FakeWord MailMerge => this;
			public FakeWord WordBasic => this;
			public FakeWord ActiveDocument => this;

			private void Note(string method) {
				ListCalls.Add(method);
				if(method==MethodThatFails) {
					throw new System.Runtime.InteropServices.COMException("Word says no.",unchecked((int)0x800A175D));
				}
			}

			public void Activate() { }
			public void Select() { }
			public void OpenDataSource(string path) { }
			public FakeWord Add() { Note("Add"); return this; }
			public FakeWord Open(string path) { Note("Open"); return this; }
			public void FilePrintSetup(string Printer,int DoNotSetAsSysDefault) { }
			public void Execute(bool doPause) { Note("Execute"); }
			public void SaveAs(object path) { Note("SaveAs"); }
			public void Close(bool doSave=true) { Note("Close"); }
		}

		///<summary>With Word's part played. Returns what was said, the errors with their details too.</summary>
		private static List<string> RunWithWord(FakeWord fakeWord,Action action) {
			FieldInfo fieldInfo=typeof(LetterMerges).GetField("_word_Application",BindingFlags.Static|BindingFlags.NonPublic)!;
			bool isUnitTestWas=CodeBase.ODBuild.IsUnitTest;
			List<string> listErrors=new List<string>();
			try {
				CodeBase.ODBuild.IsUnitTest=false;//errors are shown
				fieldInfo.SetValue(null,fakeWord);
				List<string> listMessages=WindowRig.Run(action,form => {
					if(form.GetType().Name=="FormFrame") {
						object frmHosted=WindowRig.Get<object>(WindowRig.Get<object>(form,"UIManager_"),"FrmODBaseHosted");
						if(frmHosted.GetType().Name=="FrmFriendlyException") {
							listErrors.Add(WindowRig.Get<string>(frmHosted,"_friendlyMessage"));
						}
					}
					return false;
				});
				return listErrors.Count==listMessages.Count ? listErrors : listMessages.Concat(listErrors).ToList();//an error's window is in both
			}
			finally {
				fieldInfo.SetValue(null,null);
				CodeBase.ODBuild.IsUnitTest=isUnitTestWas;
			}
		}

		///<summary>Word answers with an error while a letter is printed, previewed or its template edited: the window names the template and stays, where the program ended. A letter that was printed
		///has its commlog, also when Word could not close it.</summary>
		[TestMethod]
		public void Letter_ThatWordRefuses_IsSaid_AndAPrintedOneHasItsCommlog() {
			File.WriteAllText(Path.Combine(_letters,"sample.doc"),"Sample");
			LetterMerge letterMerge=new LetterMerge { Description="Sample letter",TemplateName="sample.doc",DataFileName="sample.txt",Category=0 };
			LetterMerges.Insert(letterMerge);
			try {
				LetterMergeFields.Insert(new LetterMergeField { LetterMergeNum=letterMerge.LetterMergeNum,FieldName="FName" });
				LetterMergeFields.RefreshCache();
				foreach((string way,string methodThatFails,bool isInImages,string said,int countCommlogs) in new[] {
					("PrintLetter","Open",false,"The letter was not printed: sample.doc",0),
					("PrintLetter","Execute",false,"The letter was not printed: sample.doc",0),
					("PrintLetter","Close",false,"The letter is printed, but Word could not close it: sample.doc",1),
					("butPreview_Click","Open",false,"Error opening document: sample.doc",0),
					("butPreview_Click","SaveAs",true,"could not be saved in the Imaging module: sample.doc",1),
					("butEditTemplate_Click","Open",false,"Error opening document: sample.doc",0) })
				{
					string what=way+" "+methodThatFails;
					Patient patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane");
					FakeWord fakeWord=new FakeWord { MethodThatFails=methodThatFails };
					List<string> listMessages=RunWithWord(fakeWord,() => {
						using FormLetterMerges formLetterMerges=new FormLetterMerges(patient);
						WindowRig.Set(formLetterMerges,"_rootFiles",Path.Combine(_folder,"Work"));
						WindowRig.Set(formLetterMerges,"_listLetterMergesForCat",new List<LetterMerge> { letterMerge });
						OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(formLetterMerges,"listLetters");
						listBox.Items.Add(letterMerge.Description);
						listBox.SelectedIndex=0;
						if(isInImages) {
							OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(formLetterMerges,"comboImageCategory");
							comboBox.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ImageCats,true).Take(1).ToList());
							comboBox.SetSelected(0);
						}
						try {
							if(way=="PrintLetter") {
								letterMerge.ImageFolder=0;
								WindowRig.CallThis(formLetterMerges,way,letterMerge,File.ReadAllBytes(Path.Combine(_letters,"sample.doc")),"Sample printer");
							}
							else {
								WindowRig.Call(formLetterMerges,way);
							}
						}
						finally {//the window was never shown, so nothing closes it: only then it lets go of the data that a template is edited with
							WindowRig.CallWith(formLetterMerges,"FormLetterMerges_Closing",new System.ComponentModel.CancelEventArgs());
						}
						Assert.AreEqual(0,Directory.GetDirectories(Path.Combine(_folder,"Work")).Length,what+": the merge's files are gone with the window.");
					});
					Assert.IsTrue(fakeWord.ListCalls.Contains(methodThatFails),what+": "+string.Join(" | ",listMessages));
					Assert.AreEqual(1,listMessages.Count,what+": "+string.Join(" | ",listMessages));
					StringAssert.Contains(listMessages[0],said,what);
					Assert.AreEqual(countCommlogs.ToString(),DataCore.GetScalar("SELECT COUNT(*) FROM commlog WHERE PatNum="+POut.Long(patient.PatNum)),what);
				}
			}
			finally {
				DataCore.NonQ("DELETE FROM lettermergefield WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum));
				DataCore.NonQ("DELETE FROM lettermerge WHERE LetterMergeNum="+POut.Long(letterMerge.LetterMergeNum));
				LetterMergeFields.RefreshCache();
			}
		}

		[TestMethod]
		public void NewTemplate_ThatWordRefuses_IsSaid() {
			foreach(string methodThatFails in new[] { "Add","SaveAs","Close" }) {
				List<string> listMessages=RunWithWord(new FakeWord { MethodThatFails=methodThatFails },() => {
					using FormLetterMergeEdit formLetterMergeEdit=new FormLetterMergeEdit(new LetterMerge { Description="Sample letter",TemplateName="new.doc",DataFileName="sample.txt" });
					WindowRig.Get<System.Windows.Forms.Control>(formLetterMergeEdit,"textTemplateName").Text="new.doc";
					WindowRig.Call(formLetterMergeEdit,"butNew_Click");
				});
				Assert.AreEqual(1,listMessages.Count,methodThatFails+": "+string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"The template could not be created. new.doc",methodThatFails);
			}
		}
		#endregion Word refuses

		///<summary>On the setup's page, as printed.</summary>
		[TestMethod]
		public void ClaimFormBackground_IsPrinted_HoweverItsNameEnds() {
			foreach((string name,ImageFormat imageFormat) in new[] { ("form.jpg",ImageFormat.Jpeg),("form.JPG",ImageFormat.Jpeg),("form2.jpeg",ImageFormat.Jpeg),("form3.png",ImageFormat.Png),
				("form4.GIF",ImageFormat.Gif) })
			{
				WritePicture(Path.Combine(_folder,name),Color.Red,imageFormat);
				ClaimForm claimForm=new ClaimForm { FontName="Arial",FontSize=9,Width=850,Height=1100,PrintImages=true,
					Items=new List<ClaimFormItem> { new ClaimFormItem { ImageFileName=name,FieldName="",FormatString="",XPos=10,YPos=10,Width=60,Height=40 } } };
				List<string> listMessages=WindowRig.Run(() => {
					using FormClaimFormEdit formClaimFormEdit=new FormClaimFormEdit(claimForm);
					using Bitmap bitmap=new Bitmap(200,200);
					using(Graphics graphics=Graphics.FromImage(bitmap)) {
						graphics.Clear(Color.White);
						WindowRig.CallWith(formClaimFormEdit,"pd2_PrintPage",new PrintPageEventArgs(graphics,new Rectangle(0,0,200,200),new Rectangle(0,0,200,200),new PageSettings()));
					}
					Assert.IsTrue(IsAbout(Color.Red,bitmap.GetPixel(40,30)),name+": "+bitmap.GetPixel(40,30));
					Assert.IsTrue(IsAbout(Color.White,bitmap.GetPixel(120,30)),name+" is as large as its item");
				});
				Assert.AreEqual(0,listMessages.Count,name+": "+string.Join(" | ",listMessages));
			}
		}

		///<summary>On the screen as on paper: the clinic's own picture when it has one.</summary>
		[TestMethod]
		public void SheetOnTheScreen_HasTheClinicsOwnPicture() {
			PrefT.UpdateBool(PrefName.EasyNoClinics,false);
			Clinic clinic=ClinicT.CreateClinic("PracticeFiles");
			_clinicNumOwn=clinic.ClinicNum;
			SetClinicNum(clinic.ClinicNum);
			WritePicture(Path.Combine(_folder,"SheetImages","logo.png"),Color.Red,ImageFormat.Png);
			WritePicture(Path.Combine(_folder,"SheetImages",clinic.ClinicNum.ToString(),"logo.png"),Color.Blue,ImageFormat.Png);
			WritePicture(Path.Combine(_folder,"SheetImages","shared.png"),Color.Red,ImageFormat.Png);
			SheetField MakeField(string name) => new SheetField { FieldType=SheetFieldType.Image,FieldName=name,FieldValue="",Width=60,Height=40 };
			Sheet sheet=new Sheet { SheetFields=new List<SheetField> { MakeField("logo.png"),MakeField("shared.png"),MakeField("gone.png") } };
			WindowRig.Run(() => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
				WindowRig.Call(formSheetFillEdit,"LoadImages");
				Assert.IsTrue(IsAbout(Color.Blue,sheet.SheetFields[0].BitmapLoaded.GetPixel(30,20)),"the clinic's own");
				Assert.IsTrue(IsAbout(Color.Red,sheet.SheetFields[1].BitmapLoaded.GetPixel(30,20)),"the practice's");
				Assert.IsNull(sheet.SheetFields[2].BitmapLoaded);
				sheet.SheetFields.ForEach(x => x.BitmapLoaded?.Dispose());
			});
		}

		///<summary>A printer that prints into a file: into the export folder; without one, where the user says.</summary>
		[TestMethod]
		public void PrintFile_GoesIntoTheExportFolder_OrWhereTheUserSays() {
			string exports=Path.Combine(_folder,"Exports");
			Directory.CreateDirectory(exports);
			Printer printer=new Printer { IsVirtualPrinter=true,FileExtension="pdf" };
			DateTime dateTime=new DateTime(2026,3,4,9,5,6,7);
			List<string> listAsked=new List<string>();
			string Ask(string name) {
				listAsked.Add(name);
				return Path.Combine(_letters,"chosen.pdf");
			}
			PrefT.UpdateString(PrefName.ExportPath,exports);
			Assert.AreEqual(Path.Combine(exports,"03_04_26_9_05_06_007.pdf"),PrintFilePath.Get(printer,dateTime,Ask));
			Assert.AreEqual(0,listAsked.Count);
			foreach(string path in new[] { "",Path.Combine(_folder,"NotThere") }) {
				PrefT.UpdateString(PrefName.ExportPath,path);
				Assert.AreEqual(Path.Combine(_letters,"chosen.pdf"),PrintFilePath.Get(printer,dateTime,Ask),path);
				Assert.AreEqual("",PrintFilePath.Get(printer,dateTime,null),"nobody to ask");
				Assert.AreEqual(Path.Combine(_letters,"03_04_26_9_05_06_007.pdf"),PrintFilePath.Get(printer,dateTime,Ask,Path.Combine(_letters,"chosen.pdf")),"the next claim of the same print");
			}
			CollectionAssert.AreEqual(new[] { "03_04_26_9_05_06_007.pdf","03_04_26_9_05_06_007.pdf" },listAsked);
			printer.FileExtension="..\\x";
			Assert.AreEqual("",PrintFilePath.Get(printer,dateTime,Ask));
			printer.IsVirtualPrinter=false;
			Assert.AreEqual("",PrintFilePath.Get(printer,dateTime,Ask));
		}
	}
}
