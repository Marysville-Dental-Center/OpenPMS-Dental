// IMG-16ALL slice 1 (docs/specs/xray-16bit-originals.md, section 11): Print a category prints a DICOM X-ray through its window; it was left out, with "One
// or more documents failed to print". The PDF is made by the image display itself, never shown and never sent to a printer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class PrintCategoryDicomDbTests {
		private string _atoZ="";
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			PdfSharpSetup.Init();//as every program does at start
			_atoZ=Path.Combine(Path.GetTempPath(),"bproc_dicom_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(_atoZ,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_atoZ);
			_patient=PatientT.CreatePatient(suffix:"PrintDicom",lName:"Sample",fName:"Jane");
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
			Directory.Delete(_atoZ,true);
		}

		private Document Import(byte[] bytes,string mimeType,string extension) {
			Document document=ImageStore.Import(bytes,Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,ImageType.Radiograph,_patient,mimeType,extension);
			Document documentOld=document.Copy();
			document.WindowingMin=100;
			document.WindowingMax=150;
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		[TestMethod]
		public void PrintCategory_ADicomXray_IsAPageOfThePdf() {
			Document documentDicom=Import(SyntheticDicom.Gray16(300,200,(x,y) => (ushort)((x<150 ? 100 : 150)*256)),"application/dicom",".dcm");
			Document documentPng=Import(FindingPicture.CreatePng(),"image/png",".png");
			List<string> listMessages=WindowRig.Run(() => {
				using ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(300,300) };
				string path=controlImageDisplay.CreatePDF(new List<Document> { documentDicom,documentPng });
				Assert.IsFalse(controlImageDisplay.ShowError,"Nothing failed.");
				using(PdfDocument pdfDocument=PdfReader.Open(path,PdfDocumentOpenMode.Import)) {
					Assert.AreEqual(2,pdfDocument.PageCount,"The DICOM X-ray and the PNG.");
				}
				File.Delete(path);
				//A DICOM that cannot be read is said to have failed, as any other image.
				File.WriteAllText(Path.Combine(ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath()),documentDicom.FileName),"not a DICOM file");
				controlImageDisplay.CreatePDF(new List<Document> { documentDicom });
				Assert.IsTrue(controlImageDisplay.ShowError);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}
	}
}
