// PARITY-WEB (docs/specs/parity-web.md, section 9): a picture or a file that came with an e-mail is saved to the patient's images in one step: the patient of the e-mail, or one that is chosen, and the category. It is
// imported as Import of the Imaging module imports a file, with its checks and its line in the audit trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Bridges;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public static class EmailAttachToImagesL {
		///<summary>patient: null for an e-mail without one, which is asked for first. Null when nothing was saved; what went wrong was said.</summary>
		public static async Task<Document?> Save(EmailAttach emailAttach,Patient? patient) {
			if(!ControlImageDisplay.IsImportAuthorized()) {
				return null;
			}
			if(patient==null) {
				MsgBox.Show("EmailAttachToImages","This e-mail belongs to no patient yet. Please choose whose image it is.");
				FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
				frmPatientSelect.ShowDialog();
				if(frmPatientSelect.IsDialogCancel) {
					return null;
				}
				long patNum=frmPatientSelect.PatNumSelected;
				try {
					patient=await Task.Run(() => Patients.GetPat(patNum));
				}
				catch(Exception ex) {
					MessageBox.Show(Lans.g("EmailAttachToImages","The patient could not be read:")+" "+ex.Message);
				}
				if(patient==null) {
					return null;
				}
			}
			//The sender chose the name: without a folder, and only its extension is used for a file.
			string fileName=EmailMessages.CleanReceivedFileName(emailAttach.DisplayedFileName)??Path.GetFileName(emailAttach.ActualFileName);
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats);
			formDefinitionPicker.Text=Lans.g("EmailAttachToImages","Save")+" "+fileName+" "+Lans.g("EmailAttachToImages","to the images of")+" "+patient.GetNameLF();
			if(formDefinitionPicker.ShowDialog()!=DialogResult.OK || formDefinitionPicker.ListDefsSelected==null || formDefinitionPicker.ListDefsSelected.Count==0) {
				return null;
			}
			if(!EmailAttachL.TryGetPath(emailAttach,out string path)) {
				return null;
			}
			string pathTemp=PrefC.GetRandomTempFile(Path.GetExtension(fileName));
			try {
				FileAtoZ.Copy(path,pathTemp,FileAtoZSourceDestination.AtoZToLocal,doOverwrite:true);
				Def defCategory=formDefinitionPicker.ListDefsSelected[0];
				int lengthMax=(int)ColumnWidths.Get<Document>(nameof(Document.Description)).Max;
				string description=fileName.Length>lengthMax ? fileName.Substring(0,lengthMax) : fileName;
				Document document=await Task.Run(() => {
					Document documentNew=ImageStore.Import(pathTemp,defCategory.DefNum,patient,doAvoidOverwrite:true,actionFields:x => x.Description=description,documentOrigin:DocumentOrigin.None);//Makes log
					if(Pearl.DoAutoUploadForImageCategory(documentNew.DocCategory)) {//as after Import
						Pearl.SetupPearlForSendingSingle(patient,documentNew,filePath:pathTemp)?.SendOnThread();//has the picture in memory before the file goes
					}
					return documentNew;
				});
				MessageBox.Show(fileName+" "+Lans.g("EmailAttachToImages","is saved in")+" "+defCategory.ItemName+", "+patient.GetNameLF()+".");
				return document;
			}
			catch(Exception ex) {
				MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,fileName,Lans.g("EmailAttachToImages","The file was not saved:")+" "+ex.Message));
				return null;
			}
			finally {
				DeleteTemp(pathTemp);
			}
		}

		private static void DeleteTemp(string path) {
			try {
				File.Delete(path);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ODException.SwallowAnyException(() => OpenPmsDentalBusiness.Api.ApiLog.Write("PARITY-WEB: the temporary copy of an attachment was not deleted: "+ex.GetType().Name));
			}
		}
	}
}
