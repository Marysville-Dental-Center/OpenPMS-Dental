// A layout that the web app's sheet editor exported (SheetLayouts/every-kind-of-field.xml, invented from end to end), imported by the program's own window, opened in its designer and exported again: nothing of
// it is lost or changed. And what the import refuses. On a scratch database; no window is shown. With OPMS_SHEET_LAYOUT_PICTURES, a folder, the designer's drawing is saved there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class SheetLayoutFileDbTests {
		///<summary>The numbers, the day and the revision are the practice's own.</summary>
		private static readonly string[] _arrayOwn={ "SheetDefNum","SheetFieldDefNum","DateTCreated","RevID","IsNew" };
		private static string PathLayout => TestDb.FindRepoFile(Path.Combine("tests","BPROCTests","SheetLayouts","every-kind-of-field.xml"));
		private string _folder="";
		private readonly List<long> _listSheetDefNums=new List<long>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_folder=Path.Combine(Path.GetTempPath(),"opms-layout-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			_listSheetDefNums.ForEach(SheetDefs.DeleteObject);
			SheetDefs.RefreshCache();
			SheetFieldDefs.RefreshCache();
			if(_folder!="") {
				Directory.Delete(_folder,recursive:true);
			}
		}

		///<summary>As Setup, Forms and Notes, Sheets, Tools, Import does with the file that was chosen. Returns the new layout's number, 0 for none.</summary>
		private long Import(string path,out List<string> listMessages) {
			long sheetDefNum=0;
			listMessages=WindowRig.Run(() => {
				using FormSheetTools formSheetTools=new FormSheetTools();
				Assert.AreNotEqual(IntPtr.Zero,formSheetTools.Handle);
				WindowRig.CallThis(formSheetTools,"ImportFile",path);
				sheetDefNum=formSheetTools.SheetDefNumImported;
			});
			if(sheetDefNum!=0) {
				_listSheetDefNums.Add(sheetDefNum);
				SheetDefs.RefreshCache();
				SheetFieldDefs.RefreshCache();
			}
			return sheetDefNum;
		}

		///<summary>Every difference between two files of a layout, with the field it is at. They are read by another reader than the program's. The order of the fields is none: the program sorts them as it draws
		///them. Nor is an element that one file has empty and the other leaves out, as the web app does with ImageData.</summary>
		private static List<string> Compare(string pathA,string pathB) {
			List<string> listDifferences=new List<string>();
			XElement xElementA=XDocument.Load(pathA).Root!;
			XElement xElementB=XDocument.Load(pathB).Root!;
			void CompareValues(string what,XElement a,XElement b) {
				foreach(string name in a.Elements().Concat(b.Elements()).Select(x => x.Name.LocalName).Distinct().Where(x => x!="SheetFieldDefs" && !_arrayOwn.Contains(x))) {
					if((a.Element(name)?.Value??"")!=(b.Element(name)?.Value??"")) {
						listDifferences.Add(what+name+": "+Show(a.Element(name))+" -> "+Show(b.Element(name)));
					}
				}
			}
			CompareValues("the layout: ",xElementA,xElementB);
			List<XElement> GetFields(XElement xElement) => xElement.Element("SheetFieldDefs")!.Elements().OrderBy(x => string.Join("|",new[] { "Language","FieldType","YPos","XPos","FieldName" }
				.Select(y => x.Element(y)!.Value.PadLeft(20))),StringComparer.Ordinal).ToList();
			List<XElement> listA=GetFields(xElementA);
			List<XElement> listB=GetFields(xElementB);
			if(listA.Count!=listB.Count) {
				listDifferences.Add("fields: "+listA.Count+" -> "+listB.Count);
			}
			for(int i=0;i<Math.Min(listA.Count,listB.Count);i++) {
				CompareValues("field "+(i+1)+" ("+listA[i].Element("FieldType")!.Value+" "+listA[i].Element("FieldName")!.Value+" "+listA[i].Element("ReportableName")!.Value+"): ",listA[i],listB[i]);
			}
			return listDifferences;
		}

		private static string Show(XElement? xElement) {
			return xElement==null ? "(not there)" : "\""+xElement.Value.Replace("\r","\\r").Replace("\n","\\n")+"\"";
		}

		[TestMethod]
		public void ALayoutOfTheWebApp_IsImportedWhole_AndExportedAsItCame() {
			long sheetDefNum=Import(PathLayout,out List<string> listMessages);
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages.Single(),"Imported.");
			SheetDef sheetDef=SheetDefs.GetSheetDef(sheetDefNum);//from the database
			Assert.AreEqual("Made-up every kind of field TreatmentPlan 27",sheetDef.Description+" "+sheetDef.SheetType+" "+sheetDef.SheetFieldDefs.Count);
			Assert.AreEqual("First line of [nameFL]\r\nSecond line, with & < > \" and accents: \u00e1\u00e9\u00ed\u00f1\u00bf\r\n\r\nFourth line after an empty one",
				sheetDef.SheetFieldDefs.Single(x => x.FieldValue.StartsWith("First line")).FieldValue);
			Assert.AreEqual("1 2 3 4 5 6 7",string.Join(" ",sheetDef.SheetFieldDefs.Where(x => x.TabOrder>0).Select(x => x.TabOrder).OrderBy(x => x)));
			Assert.AreEqual("Yes No",string.Join(" ",sheetDef.SheetFieldDefs.Where(x => x.RadioButtonGroup=="MadeUpChoice").OrderBy(x => x.TabOrder).Select(x => x.UiLabelMobileRadioButton)));
			string path=Path.Combine(_folder,"again.xml");
			SheetDefFiles.Write(path,sheetDef);//as Export does
			List<string> listDifferences=Compare(PathLayout,path);
			Assert.AreEqual(0,listDifferences.Count,string.Join("\r\n",listDifferences));
			//and once more, from the program's own file
			sheetDefNum=Import(path,out _);
			string pathThird=Path.Combine(_folder,"third.xml");
			SheetDefFiles.Write(pathThird,SheetDefs.GetSheetDef(sheetDefNum));
			listDifferences=Compare(path,pathThird);
			Assert.AreEqual(0,listDifferences.Count,string.Join("\r\n",listDifferences));
		}

		///<summary>In the designer: 24 fields in the sheet's own language and 3 in Spanish, and drawn where the file has them, in their colors.</summary>
		[TestMethod]
		public void ALayoutOfTheWebApp_OpensInTheDesigner() {
			long sheetDefNum=Import(PathLayout,out _);
			List<string> listMessages=WindowRig.Run(() => {
				using FormSheetDefEdit formSheetDefEdit=new FormSheetDefEdit(SheetDefs.GetSheetDef(sheetDefNum));
				Assert.AreNotEqual(IntPtr.Zero,formSheetDefEdit.Handle);
				WindowRig.Call(formSheetDefEdit,"FormSheetDefEdit_Load");
				OpenPmsDental.UI.ListBox listBoxFields=WindowRig.Get<OpenPmsDental.UI.ListBox>(formSheetDefEdit,"listBoxFields");
				Assert.AreEqual(24,listBoxFields.Items.Count);
				using(Bitmap bitmap=Draw(formSheetDefEdit,"default")) {
					Assert.IsTrue(Count(bitmap,new Rectangle(250,40,300,24),x => x.B>200 && x.R<90 && x.G<90)>100,"The heading is blue, in the middle.");
					Assert.AreEqual(0,Count(bitmap,new Rectangle(52,42,150,20),x => x.B>200 && x.R<90 && x.G<90),"It is centered.");
					Assert.IsTrue(Count(bitmap,new Rectangle(50,249,700,3),x => x.R>200 && x.G<90 && x.B<90)>=690,"The line is red.");
					Assert.IsTrue(Count(bitmap,new Rectangle(49,259,342,3),x => x.G>90 && x.R<90 && x.B<90)>=330,"The frame is green.");
				}
				OpenPmsDental.UI.ComboBox comboLanguages=WindowRig.Get<OpenPmsDental.UI.ComboBox>(formSheetDefEdit,"comboLanguages");
				Assert.AreEqual(3,comboLanguages.Items.Count,"Add New, Default and Spanish");
				comboLanguages.SelectedIndex=2;
				WindowRig.Call(formSheetDefEdit,"comboLanguages_SelectionChangeCommitted");
				Assert.AreEqual(3,listBoxFields.Items.Count);
				Draw(formSheetDefEdit,"spanish").Dispose();
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		private static Bitmap Draw(FormSheetDefEdit formSheetDefEdit,string name) {
			Bitmap bitmap=new Bitmap(850,1100);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.White);
				WindowRig.CallThis(formSheetDefEdit,"panelMain_Paint",formSheetDefEdit,new PaintEventArgs(g,new Rectangle(0,0,850,1100)));
			}
			string folder=Environment.GetEnvironmentVariable("OPMS_SHEET_LAYOUT_PICTURES")??"";
			if(folder!="") {
				Directory.CreateDirectory(folder);
				bitmap.Save(Path.Combine(folder,"designer-"+name+".png"),ImageFormat.Png);
			}
			return bitmap;
		}

		private static int Count(Bitmap bitmap,Rectangle rectangle,Func<Color,bool> func) {
			return Enumerable.Range(rectangle.X,rectangle.Width).Sum(x => Enumerable.Range(rectangle.Y,rectangle.Height).Count(y => func(bitmap.GetPixel(x,y))));
		}

		///<summary>A file can come from anybody: one with a document type of its own is refused as a whole, and so is one that is no layout.</summary>
		[TestMethod]
		[DataRow("<!DOCTYPE SheetDef [<!ENTITY e \"Words\">]><SheetDef><Description>&e;</Description><SheetType>PatientForm</SheetType><SheetFieldDefs/></SheetDef>")]
		[DataRow("<SheetDef><Description>Cut off")]
		[DataRow("<Other/>")]
		[DataRow("No XML at all")]
		[DataRow("")]
		public void AFileThatIsNoLayout_IsRefused(string text) {
			string path=Path.Combine(_folder,"bad.xml");
			File.WriteAllText(path,text);
			Assert.AreEqual(0,Import(path,out List<string> listMessages));
			StringAssert.Contains(listMessages.Single(),"Invalid file format.");
		}

		[TestMethod]
		public void ALayoutWithoutFields_IsImported() {
			string path=Path.Combine(_folder,"empty.xml");
			File.WriteAllText(path,"<SheetDef><Description>Made-up empty</Description><SheetType>PatientForm</SheetType><FontSize>10</FontSize><FontName>Arial</FontName><Width>850</Width><Height>1100</Height><PageCount>1</PageCount></SheetDef>");
			long sheetDefNum=Import(path,out List<string> listMessages);
			StringAssert.Contains(listMessages.Single(),"Imported.");
			Assert.AreEqual(0,SheetDefs.GetSheetDef(sheetDefNum).SheetFieldDefs.Count);
		}
	}
}
