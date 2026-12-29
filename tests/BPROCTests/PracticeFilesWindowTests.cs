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
			SetClinicNum(5);
			WritePicture(Path.Combine(_folder,"SheetImages","logo.png"),Color.Red,ImageFormat.Png);
			WritePicture(Path.Combine(_folder,"SheetImages","5","logo.png"),Color.Blue,ImageFormat.Png);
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
	}
}
