// The path of a file a record names: a document's, an EOB's, an amendment's, their thumbnails', the attachments of e-mails and claims, the images of sheets,
// claim forms, the wiki and e-mails, letter templates, and the folder a patient's row names. Every read, export, copy, move and delete of these files gets
// its path here, for a folder and for cloud storage alike, so the stored name is checked before the file is used (docs/port-notes/IMG-NAMES.md). Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using CodeBase;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	///<summary>TryGet... answers null when there is no name or it is not used; Get... throws an ODException a person can read when it is not used, and joins a blank name
	///to the folder, which is no file. A name that is not used gets one line in the log, with the number of the record and never the name.</summary>
	public static class StoredFiles {
		private const string LOG_FOLDER="StoredFiles";

		///<summary>What a person reads when a file is not opened, exported, copied or saved because of its stored name.</summary>
		public static string TextNotUsed {
			get { return Lans.g("ImageStore","The file cannot be opened: the name stored for it is not the name of a file."); }
		}

		public static string TextFolderNotUsed {
			get { return Lans.g("ImageStore","The patient's image folder cannot be opened: the name stored for it is not the name of a folder."); }
		}

		#region Documents
		///<summary>With a blank folder and the images read through the OpenPMS API: a copy of the file on this computer, to be opened, read or copied; what is written into it is lost. When the file is gone, a path
		///at which there is none, as in the folder. Waits for the answer; throws ApiException when there is none.</summary>
		public static string? TryGetPath(string? patFolder,Document document) {
			if(Api.ImagesArea.ImageFiles.IsFor(patFolder)) {//READS-IMAGES
				if(document.DocNum<=0 || string.IsNullOrEmpty(document.FileName)) {
					return null;
				}
				return Api.ImagesArea.ImageFiles.MakeNamedCopy(document)??ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),"DocNum"+document.DocNum.ToString()+"-missing"+Path.GetExtension(document.FileName));
			}
			return TryGetPath(patFolder,document.FileName,GetRecord(document));
		}

		public static string GetPath(string? patFolder,Document document) {
			if(Api.ImagesArea.ImageFiles.IsFor(patFolder)) {//READS-IMAGES
				return TryGetPath(patFolder,document)??"";
			}
			return GetPath(patFolder,document.FileName,GetRecord(document));
		}

		///<summary>Thumbnails\[the document's file name] in the patient's folder.</summary>
		public static string? TryGetThumbnailPath(string? patFolder,Document document) {
			if(string.IsNullOrWhiteSpace(patFolder)) {
				return null;
			}
			return TryGetPath(ODFileUtils.CombinePaths(patFolder,"Thumbnails"),document);
		}

		private static string GetRecord(Document document) {
			return "DocNum "+document.DocNum.ToString();
		}
		#endregion Documents

		#region EOBs, amendments and claim attachments
		public static string? TryGetPath(string? eobFolder,EobAttach eobAttach) {
			return TryGetPath(eobFolder,eobAttach.FileName,GetRecord(eobAttach));
		}

		public static string GetPath(string? eobFolder,EobAttach eobAttach) {
			return GetPath(eobFolder,eobAttach.FileName,GetRecord(eobAttach));
		}

		private static string GetRecord(EobAttach eobAttach) {
			return "EobAttachNum "+eobAttach.EobAttachNum.ToString();
		}

		public static string? TryGetPath(string? amdFolder,EhrAmendment ehrAmendment) {
			return TryGetPath(amdFolder,ehrAmendment.FileName,GetRecord(ehrAmendment));
		}

		public static string GetPath(string? amdFolder,EhrAmendment ehrAmendment) {
			return GetPath(amdFolder,ehrAmendment.FileName,GetRecord(ehrAmendment));
		}

		private static string GetRecord(EhrAmendment ehrAmendment) {
			return "EhrAmendmentNum "+ehrAmendment.EhrAmendmentNum.ToString();
		}

		///<summary>The image in the patient's folder that a sent claim attachment names.</summary>
		public static string? TryGetPath(string? patFolder,ClaimAttach claimAttach) {
			return TryGetPath(patFolder,claimAttach.ActualFileName,"ClaimAttachNum "+claimAttach.ClaimAttachNum.ToString());
		}
		#endregion EOBs, amendments and claim attachments

		#region Attachments of e-mails and claims
		///<summary>The file of an e-mail's or a template's attachment in the e-mail attachments folder. Read through the OpenPMS API: of a copy on this computer (EmailAttachStore); waits for the answer then, and
		///throws ApiException when there is none.</summary>
		public static string? TryGetAttachPath(EmailAttach emailAttach) {
			if(Api.Email.EmailAttachStore.IsOn) {//READS-SETUP
				return Api.Email.EmailAttachStore.TryGetPath(emailAttach);
			}
			return TryGetAttachPath(emailAttach.ActualFileName,"EmailAttachNum "+emailAttach.EmailAttachNum.ToString());
		}

		///<summary>The file of a claim's attachment, which is kept in the e-mail attachments folder too.</summary>
		public static string? TryGetAttachPath(ClaimAttach claimAttach) {
			return TryGetAttachPath(claimAttach.ActualFileName,"ClaimAttachNum "+claimAttach.ClaimAttachNum.ToString());
		}

		public static string GetAttachPath(EmailAttach emailAttach) {
			return TryGetAttachPath(emailAttach)??throw new ODException(TextNotUsed);
		}

		public static string GetAttachPath(ClaimAttach claimAttach) {
			return TryGetAttachPath(claimAttach)??throw new ODException(TextNotUsed);
		}

		public static string? TryGetAttachPath(string? actualFileName,string record,Action<string>? actionLog=null) {
			if(string.IsNullOrEmpty(actualFileName)) {
				return null;
			}
			if(!IsAttachName(actualFileName)) {
				WriteLog(record,actionLog);
				return null;
			}
			return FileAtoZ.CombinePaths(EmailAttaches.GetAttachPathToRead(),actualFileName);
		}

		///<summary>True for a name the program gives an attachment: a plain name, or one in the In or Out folder it makes (EmailAttaches.CreateAttach).</summary>
		public static bool IsAttachName(string actualFileName) {
			string[] arrayParts=actualFileName.Split('\\','/');
			bool isInFolder=arrayParts.Length==2 && (arrayParts[0].Equals("In",StringComparison.OrdinalIgnoreCase) || arrayParts[0].Equals("Out",StringComparison.OrdinalIgnoreCase));
			return (arrayParts.Length==1 || isInFolder) && PathInside.IsFileName(arrayParts[^1]);
		}
		#endregion Attachments of e-mails and claims

		#region Images and templates people put into a folder
		///<summary>The background image of a claim form, in the A to Z folder.</summary>
		public static string? TryGetClaimFormImagePath(ClaimFormItem claimFormItem) {
			return TryGetImagePathBelow(ImageStore.GetPreferredAtoZpath(),claimFormItem.ImageFileName,"ClaimFormItemNum "+claimFormItem.ClaimFormItemNum.ToString());
		}

		///<summary>An image of a sheet or its layout, in the SheetImages folder.</summary>
		public static string? TryGetSheetImagePath(string? fieldName) {
			return TryGetImagePathBelow(SheetUtil.GetImagePath(),fieldName,"An image field of a sheet");
		}

		///<summary>TryGetSheetImagePath, or the clinic's own image of the same name when it has one. Blank for the picture that is built into the program: it needs no folder.</summary>
		public static string? TryGetClinicSheetImagePath(string? fieldName) {
			if(fieldName==SheetPictures.PatientInfo) {
				return "";
			}
			string? path=TryGetSheetImagePath(fieldName);
			return path==null ? null : TryGetImagePathBelow(SheetUtil.GetClinicImagePath(fieldName),fieldName,"An image field of a sheet");
		}

		///<summary>An image of the wiki by the name in the page's text, or of an e-mail by the one in its body.</summary>
		public static string? TryGetMarkupImagePath(string? imageName,bool isEmail) {
			return isEmail ? TryGetImagePathBelow(ImageStore.GetEmailImagePath(),imageName,"An image of an e-mail")
				: TryGetImagePathBelow(WikiPages.GetWikiPath(),imageName,"An image of a wiki page");
		}

		public static string? TryGetLetterTemplatePath(LetterMerge letterMerge) {
			return TryGetPathBelow(PrefC.GetString(PrefName.LetterMergePath),letterMerge.TemplateName,"LetterMergeNum "+letterMerge.LetterMergeNum.ToString()+", template");
		}

		public static string? TryGetLetterDataPath(LetterMerge letterMerge) {
			return TryGetPathBelow(PrefC.GetString(PrefName.LetterMergePath),letterMerge.DataFileName,"LetterMergeNum "+letterMerge.LetterMergeNum.ToString()+", data file");
		}

		///<summary>For a name that may have folders of its own (PathInside.GetPathBelow). As TryGetPath else.</summary>
		public static string? TryGetPathBelow(string? folder,string? relative,string record,Action<string>? actionLog=null) {
			if(string.IsNullOrEmpty(relative) || string.IsNullOrWhiteSpace(folder)) {
				return null;
			}
			string? path=PathInside.GetPathBelow(folder,relative);
			if(path==null) {
				WriteLog(record,actionLog);
			}
			return path;
		}

		///<summary>With the '/' of cloud storage, when images are there.</summary>
		private static string? TryGetImagePathBelow(string? folder,string? relative,string record) {
			string? path=TryGetPathBelow(folder,relative,record);
			return path==null ? null : CloudStorage.PathTidy(path);
		}
		#endregion Images and templates people put into a folder

		#region The patient's folder
		///<summary>The image folder of a patient under the A to Z folder, by the name in the patient's row: [its first letter]\[the name].</summary>
		public static string? TryGetPatientFolder(string? atoZPath,string? imageFolder,long patNum) {
			if(string.IsNullOrEmpty(imageFolder)) {
				return null;
			}
			string folderLetter=imageFolder.Substring(0,1).ToUpper();
			//Without an A to Z folder the path is relative, as it always was; ImageStore.GetPatientFolder refuses that itself.
			string? path=string.IsNullOrEmpty(atoZPath)
				? (PathInside.IsFileName(imageFolder) ? ODFileUtils.CombinePaths(folderLetter,imageFolder) : null)
				: PathInside.GetFilePath(ODFileUtils.CombinePaths(atoZPath,folderLetter),imageFolder);
			if(path==null) {
				WriteLog("PatNum "+patNum.ToString()+", image folder",null);
			}
			return path;
		}

		public static string GetPatientFolder(string? atoZPath,Patient patient) {
			return TryGetPatientFolder(atoZPath,patient.ImageFolder,patient.PatNum)??throw new ODException(TextFolderNotUsed);
		}
		#endregion The patient's folder

		///<summary>For a caller that has the name alone. record is what the log says in place of the name, for example "DocNum 12". actionLog takes the log's line in a
		///test.</summary>
		public static string? TryGetPath(string? folder,string? fileName,string record,Action<string>? actionLog=null) {
			if(string.IsNullOrEmpty(fileName) || string.IsNullOrWhiteSpace(folder)) {
				return null;
			}
			string? path=PathInside.GetFilePath(folder,fileName);
			if(path==null) {
				WriteLog(record,actionLog);
			}
			return path;
		}

		private static string GetPath(string? folder,string? fileName,string record) {
			if(string.IsNullOrEmpty(fileName)) {
				return ODFileUtils.CombinePaths(folder,"");
			}
			if(string.IsNullOrWhiteSpace(folder) && PathInside.IsFileName(fileName)) {
				return fileName;//images in the database have no folder: the name alone, which nobody opens
			}
			return TryGetPath(folder,fileName,record)??throw new ODException(TextNotUsed);
		}

		private static void WriteLog(string record,Action<string>? actionLog) {
			string line=record+": the stored name is not used, it is not a name in its folder.";
			if(actionLog==null) {
				Logger.WriteLine(line,LOG_FOLDER);
				return;
			}
			actionLog(line);
		}
	}
}
