using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using CodeBase;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EmailAttaches{
		public static long Insert(EmailAttach emailAttach) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				emailAttach.EmailAttachNum=Meth.GetLong(MethodBase.GetCurrentMethod(),emailAttach);
				return emailAttach.EmailAttachNum;
			}
			return Crud.EmailAttachCrud.Insert(emailAttach);
		}

		public static void InsertMany(List<EmailAttach> listEmailAttaches) {
			if(listEmailAttaches.Count==0) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listEmailAttaches);
				return;
			}
			Crud.EmailAttachCrud.InsertMany(listEmailAttaches);
		}

		public static List<EmailAttach> GetForEmail(long emailMessageNum) {
			Meth.NoCheckMiddleTierRole();
			List<long> listEmailMessageNums=new List<long>() { emailMessageNum };
			return GetForEmails(listEmailMessageNums);
		}

		public static List<EmailAttach> GetForEmails(List<long> listEmailMessageNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EmailAttach>>(MethodBase.GetCurrentMethod(),listEmailMessageNums);
			}
			List<EmailAttach> listEmailAttaches=new List<EmailAttach>();
			if(listEmailMessageNums==null || listEmailMessageNums.Count==0) {
				return listEmailAttaches;
			}
			//Skip all attachments that are for EmailMessageNum of 0 because those are meant for Templates, not emails.
			//Use GetForTemplate() instead of GetForEmails if you want all template attachments.
			List<long> listEmailMessageNumsFiltered=listEmailMessageNums.FindAll(x => x!=0);
			if(listEmailMessageNumsFiltered.Count < 1) {
				return listEmailAttaches;
			}
			string command="SELECT * FROM emailattach WHERE EmailMessageNum IN("+string.Join(",",listEmailMessageNums)+")";
			return Crud.EmailAttachCrud.SelectMany(command);
		}

		///<summary>Gets one EmailAttach from the db. Used by Patient Portal.</summary>
		public static EmailAttach GetOne(long emailAttachNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<EmailAttach>(MethodBase.GetCurrentMethod(),emailAttachNum);
			}
			return Crud.EmailAttachCrud.SelectOne(emailAttachNum);
		}

		///<summary>A name for a stored attachment: the date, the time and four letters, which make it unique, and the name it is shown by, shortened and with its ending
		///(TextFit.FileName), so that the record has the whole name of its file.</summary>
		public static string GetNewFileName(string displayedFileName) {
			Meth.NoCheckMiddleTierRole();
			return DateTime.Now.ToString("yyyyMMdd")+"_"+DateTime.Now.TimeOfDay.Ticks.ToString()+"_"+MiscUtils.CreateRandomAlphaNumericString(4)+"_"
				+TextFit.FileName(displayedFileName);
		}

		///<summary>Throws exceptions.  Creates a new file within the Out subfolder of the email attachment path (inside OpenDentImages) and returns an EmailAttach object referencing the new file.  The displayFileName will always contain valid file name characters, because it is either a hard coded value or is based on an existing valid file name.  The actual file name will end with the displayFileName, so that the actual files are easier to locate and have the same file extension as the displayedFileName.</summary>
		public static EmailAttach CreateAttach(string displayedFileName,byte[] byteArrayData) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Email)) {
				return Api.Email.ApiEmail.CreateOutboundAttach(displayedFileName,byteArrayData);//OS-EMAIL: the API names it, this computer writes it.
			}
			return CreateAttach(displayedFileName,"",byteArrayData,true);
		}

		///<summary>Throws exceptions.  Creates a new file inside of the email attachment path (inside OpenDentImages) and returns an EmailAttach object 
		///referencing the new file.  If isOutbound is true, then the file will be saved to the "Out" subfolder, otherwise the file will be saved to the 
		///"In" subfolder.  The displayFileName will always contain valid file name characters, because it is either a hard coded value or is based on an 
		///existing valid file name.  If a file already exists matching the actualFileName, then an exception will occur.  Set actualFileName to empty 
		///string to generate a unique actual file name.  If the actual file name is generated, then actual file name will end with the displayFileName, 
		///so that the actual files are easier to locate and have the same file extension as the displayedFileName.</summary>
		public static EmailAttach CreateAttach(string displayedFileName,string actualFileName,byte[] byteArrayData,bool isOutbound) {
			Meth.NoCheckMiddleTierRole();
			if(isOutbound && string.IsNullOrEmpty(actualFileName) && Api.ApiRouting.IsRouted(Api.ApiArea.Email)) {
				return Api.Email.ApiEmail.CreateOutboundAttach(displayedFileName,byteArrayData);//OS-EMAIL: the API names it, this computer writes it.
			}
			EmailAttach emailAttach=new EmailAttach();
			emailAttach.DisplayedFileName=displayedFileName;
			actualFileName=TextFit.CleanFileName(actualFileName);//Clean the actual file name for the OS and the column.
			if(String.IsNullOrEmpty(emailAttach.DisplayedFileName)) {
				//This could only happen for malformed incoming emails, but should not happen.  Name uniqueness is virtually guaranteed below.
				//The actual file name will not have an extension, so the user will be asked to pick the program to open the attachment with when
				//the attachment is double-clicked.
				emailAttach.DisplayedFileName="attach";
			}
			string attachDir=GetAttachPath();
			string subDir="In";
			if(isOutbound) {
				subDir="Out";
			}			
			if(!FileAtoZ.IsInCloud(attachDir) && !Directory.Exists(ODFileUtils.CombinePaths(attachDir,subDir))) {
				try {
					Directory.CreateDirectory(ODFileUtils.CombinePaths(attachDir,subDir));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					throw new AttachStoreException(ex.Message,isFolderMissing:false,ex);
				}
			}
			if(String.IsNullOrEmpty(actualFileName)) {
				while(true) {
					if(!String.IsNullOrEmpty(emailAttach.ActualFileName)) {
						if(!FileAtoZ.Exists(FileAtoZ.CombinePaths(attachDir,emailAttach.ActualFileName))) {
							break;
						}
					}
					//Display name is tacked onto actual file name last as to ensure file extensions are the same.
					emailAttach.ActualFileName=FileAtoZ.CombinePaths(subDir,GetNewFileName(emailAttach.DisplayedFileName));
				}
			}
			else {
				//The caller wants a specific actualFileName.  Use the given name as is.
				emailAttach.ActualFileName=FileAtoZ.CombinePaths(subDir,actualFileName);
			}
			string attachFilePath=StoredFiles.GetAttachPath(emailAttach);
			if(FileAtoZ.Exists(attachFilePath)) {
				throw new ApplicationException("Email attachment could not be saved because a file with the same name already exists.");
			}
			try {
				FileAtoZ.WriteAllBytes(attachFilePath,byteArrayData);
			}
			catch(Exception ex) {
				try {
					if(FileAtoZ.Exists(attachFilePath)) {
						FileAtoZ.Delete(attachFilePath);
					}
				}
				catch {
					//We tried our best to delete the file, and there is nothing else to try.
				}
				throw new AttachStoreException(ex.Message,isFolderMissing:false,ex);//Show the initial error message, even if the Delete() failed.
			}
			return emailAttach;
		}

		///<summary>Returns patient's AtoZ path if local AtoZ is used.  Returns Cloud AtoZ path if Dropbox is used. Returns temp path if in database. Throws AttachStoreException when this computer doesn't reach the image
		///folder: without it the path would be one in the folder where the program runs, and a patient's file would stay on this computer.</summary>
		public static string GetAttachPath() {
			Meth.NoCheckMiddleTierRole();
			if(Api.Email.EmailAttachStore.IsOn) {//READS-SETUP: a folder of this computer; the files go through the OpenPMS API
				return Api.Email.EmailAttachStore.GetFolder();
			}
			string attachPath;
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				string pathImages=ImageStore.GetPreferredAtoZpath();
				if(!IsImageFolder(pathImages)) {
					throw new AttachStoreException(TextFolderMissing,isFolderMissing:true);
				}
				attachPath=ODFileUtils.CombinePaths(pathImages,"EmailAttachments");
				if(!Directory.Exists(attachPath)) {
					if(!Directory.Exists(pathImages)) {//a path is set for this computer, and nothing is there: no folder of that name is begun
						throw new AttachStoreException(TextFolderMissing,isFolderMissing:true);
					}
					try {
						Directory.CreateDirectory(attachPath);
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						throw new AttachStoreException(TextFolderMissing,isFolderMissing:true,ex);
					}
				}
				return attachPath;
			}
			if(CloudStorage.IsCloudStorage) {
				attachPath=ODFileUtils.CombinePaths(ImageStore.GetPreferredAtoZpath(),"EmailAttachments",'/');//Gets Cloud path with EmailAttachments folder.
				return attachPath;
			}
			//For users who have the A to Z folders disabled, there is no defined image path, so we
			//have to use a temp path.  This means that the attachments might be available immediately afterward,
			//but probably not later.
			attachPath=ODFileUtils.CombinePaths(Path.GetTempPath(),ProgramNames.TempFolderName);//Have to use Path.GetTempPath() here instead of PrefL.GetTempPathFolder() because we can't access PrefL.
			return attachPath;
		}

		private static string TextFolderMissing => Lans.g("EmailAttaches","This computer doesn't reach the image folder, so a file can't be attached or opened. Nothing was saved.");

		///<summary>Before new e-mail is received: throws AttachStoreException when this computer doesn't reach the place where the attachments go.</summary>
		public static void CheckFolder() {
			Meth.NoCheckMiddleTierRole();
			GetAttachPath();
			if(CloudStorage.IsCloudStorage && !CloudStorage.FileExists(FileAtoZ.CombinePaths(ImageStore.GetPreferredAtoZpath(),"A"))) {//as at the program's start
				throw new AttachStoreException(TextFolderMissing,isFolderMissing:true);
			}
		}

		///<summary>False for none, and for one that would be looked for in the folder where the program runs.</summary>
		private static bool IsImageFolder(string pathImages) {
			return !string.IsNullOrWhiteSpace(pathImages) && Path.IsPathFullyQualified(pathImages);
		}

		///<summary>To open a file: GetAttachPath, or a folder that is not there when this computer doesn't reach the image folder, so that whoever opens the file says that it was not found.</summary>
		internal static string GetAttachPathToRead() {
			if(!Api.Email.EmailAttachStore.IsOn && PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ && !IsImageFolder(ImageStore.GetPreferredAtoZpath())) {
				return ODFileUtils.CombinePaths(Path.GetTempPath(),"EmailAttachments"+Guid.NewGuid().ToString("N"));
			}
			return GetAttachPath();
		}

		///<summary>Returns all EmailAttaches assocaited to a specific EmailTemplateNum.</summary>
		public static List<EmailAttach> GetForTemplate(long emailTemplateNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EmailAttach>>(MethodBase.GetCurrentMethod(),emailTemplateNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Email)) {//READS-TASKS B8
				return Api.Email.MessageReads.GetAttachesOfTemplate(emailTemplateNum);
			}
			string command="SELECT * FROM emailattach WHERE EmailTemplateNum="+POut.Long(emailTemplateNum);
			return Crud.EmailAttachCrud.SelectMany(command);
		}

		///<summary>OS-EMAIL: a file of this computer attached to an outgoing e-mail: copied into the e-mail attachments folder under the name the
		///OpenPMS API gives (allocateEmailAttach), or, without the area routed, under the program's own name (CreateAttach). Throws.</summary>
		public static EmailAttach CreateAttachFromFile(string displayedFileName,string filePathLocal) {
			Meth.NoCheckMiddleTierRole();
			return CreateAttach(displayedFileName,File.ReadAllBytes(filePathLocal));
		}

		///<summary>OS-EMAIL: the attachments of a template, as its window has them now and had them when it was opened. A message's go with it.</summary>
		public static void SyncOfTemplate(long emailTemplateNum,List<EmailAttach> listEmailAttachesNew,List<EmailAttach> listEmailAttachesOld) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Email)) {
				Api.Email.ApiEmail.SyncTemplateAttaches(emailTemplateNum,listEmailAttachesNew,listEmailAttachesOld);
				return;
			}
			Sync(0,listEmailAttachesNew,listEmailAttachesOld);//0: the old ones are given
		}

		///<summary>Syncs a given list of EmailAttaches to a list of old EmailAttaches.
		///If emailAttachOld is not provided, it will use the emailMessageNum passed in to get the "old" attachments from the database.</summary>
		public static void Sync(long emailMessageNum,List<EmailAttach> listEmailAttachesNew,List<EmailAttach> listEmailAttachesOld=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),emailMessageNum,listEmailAttachesNew,listEmailAttachesOld);
				return;
			}
			if(listEmailAttachesOld==null) {
				listEmailAttachesOld=GetForEmail(emailMessageNum);//Get attachments from the database.
			}
			Crud.EmailAttachCrud.Sync(listEmailAttachesNew,listEmailAttachesOld);
		}
	}
}