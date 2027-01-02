// PARITY-WEB (docs/specs/parity-web.md, section 9): a file that came with an e-mail is saved to the patient's images. On a scratch database, with the images in a folder of its own. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class EmailAttachToImagesTests {
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_folder=Directory.CreateTempSubdirectory("OpmsMailImages").FullName;
			for(char c='A';c<='Z';c++) {//by them the program knows an image folder
				Directory.CreateDirectory(Path.Combine(_folder,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_folder!="") {
				PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
				Directory.Delete(_folder,recursive:true);
			}
		}

		///<summary>An attachment as a received e-mail has it: the file by the program's name, and the name that the sender gave it.</summary>
		private EmailAttach MakeAttach(string displayedFileName) {
			string folderIn=Path.Combine(EmailAttaches.GetAttachPath(),"In");
			Directory.CreateDirectory(folderIn);
			using(Bitmap bitmap=new Bitmap(40,30)) {
				bitmap.Save(Path.Combine(folderIn,"20270101_sample.png"),ImageFormat.Png);
			}
			return new EmailAttach { DisplayedFileName=displayedFileName,ActualFileName=Path.Combine("In","20270101_sample.png") };
		}

		///<summary>Chooses the category in the window that names the file and the patient, or closes it.</summary>
		private static List<string> Save(EmailAttach emailAttach,Patient patient,long defNumCategory,out string title,out Document? document) {
			string text="";
			Document? documentSaved=null;
			List<string> listMessages=WindowRig.Run(() => {
				System.Threading.Tasks.Task<Document?> task=EmailAttachToImagesL.Save(emailAttach,patient);
				while(!task.IsCompleted) {//it is imported in the background
					Application.DoEvents();
					System.Threading.Thread.Sleep(5);
				}
				documentSaved=task.Result;
			},form => {
				if(!(form is FormDefinitionPicker)) {
					return false;
				}
				text=form.Text;
				if(defNumCategory==0) {
					return false;
				}
				form.BeginInvoke(new Action(() => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					grid.SetSelected(grid.ListGridRows.FindIndex(x => ((Def)x.Tag).DefNum==defNumCategory),true);
					WindowRig.Call(form,"butOK_Click");
				}));
				return true;
			});
			title=text;
			document=documentSaved;
			return listMessages;
		}

		[TestMethod]
		public void AnAttachment_IsSavedInTheCategory_WithItsNameAndAnAuditLine() {
			Patient patient=PatientT.CreatePatient(suffix:"Mail",lName:"Sample",fName:"Jane");
			Def defCategory=Defs.GetDefsForCategory(DefCat.ImageCats,true).First();
			EmailAttach emailAttach=MakeAttach("..\\front tooth.png");
			Save(emailAttach,patient,0,out string title,out Document? document);
			Assert.IsNull(document,"Closed without a category: nothing is saved.");
			Assert.AreEqual(0,Documents.GetAllWithPat(patient.PatNum).Length);
			StringAssert.Contains(title,"front tooth.png to the images of "+patient.GetNameLF());
			List<string> listMessages=Save(emailAttach,patient,defCategory.DefNum,out _,out document);
			StringAssert.Contains(listMessages.Last(),"is saved in "+defCategory.ItemName);
			Document documentStored=Documents.GetAllWithPat(patient.PatNum).Single();
			Assert.AreEqual(document!.DocNum,documentStored.DocNum);
			Assert.AreEqual(defCategory.DefNum+" front tooth.png .png",documentStored.DocCategory+" "+documentStored.Description+" "+Path.GetExtension(documentStored.FileName));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+patient.PatNum+" AND PermType="+(int)EnumPermType.ImageCreate));
		}
	}
}
