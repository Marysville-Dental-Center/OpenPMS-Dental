// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): giving the OpenPMS API the file of a claim's attachment, and opening one, each behind a progress window. Used while claims are read through the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;

namespace OpenPmsDental {
	internal static class ClaimAttachL {
		///<summary>False: cancelled, or it failed, which was said.</summary>
		private static bool TryRun(IWin32Window owner,string textRunning,string textFailed,Action action) {
			ProgressWin progressWin=new ProgressWin { StartingMessage=textRunning };
			progressWin.ActionMain=() => action();
			try {
				progressWin.ShowDialog();
			}
			catch(Exception ex) when(ex is ApiException || ex is ODException || ImageSaveL.IsOfFile(ex)) {
				ApiLog.Write("Claim attachments: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				MessageBox.Show(owner,textFailed+"\r\n"+ex.Message);
				return false;
			}
			return !progressWin.IsCancelled;
		}

		///<summary>actualFileName: the name under which the claim keeps the file. False: nothing is attached; why was said, unless somebody cancelled.</summary>
		public static bool TryGive(IWin32Window owner,long claimNum,string displayedFileName,string extension,byte[] arrayFile,out string actualFileName) {
			string name="";
			Guid fileKey=Guid.NewGuid();
			bool isGiven=TryRun(owner,Lan.g(nameof(ClaimAttachL),"Storing the file..."),Lan.g(nameof(ClaimAttachL),"The file could not be stored, so it was not attached."),
				() => name=ClaimAttachStore.Give(claimNum,displayedFileName,extension,arrayFile,fileKey));
			actualFileName=name;
			return isGiven && name!="";
		}

		///<summary>arrayFileNew: the file of one that was attached in this window; null for one that the claim has had.</summary>
		public static string? MakeCopy(IWin32Window owner,long claimNum,ClaimAttach claimAttach,byte[]? arrayFileNew) {
			string? path=null;
			bool isDone=TryRun(owner,Lan.g(nameof(ClaimAttachL),"Reading the file..."),Lan.g(nameof(ClaimAttachL),"The attachment could not be read."),() => {
				if(arrayFileNew==null) {
					path=ClaimAttachStore.MakeCopy(claimNum,claimAttach);
					return;
				}
				string pathNew=PrefC.GetRandomTempFile(Path.GetExtension(claimAttach.ActualFileName));
				File.WriteAllBytes(pathNew,arrayFileNew);
				path=pathNew;
			});
			if(isDone && path==null) {
				MessageBox.Show(owner,Lan.g(nameof(ClaimAttachL),"The file of this attachment cannot be found:")+" "+claimAttach.DisplayedFileName);
			}
			return isDone ? path : null;
		}

		///<summary>In the program that opens this kind of file.</summary>
		public static void Open(IWin32Window owner,long claimNum,ClaimAttach claimAttach,byte[]? arrayFileNew) {
			string? path=MakeCopy(owner,claimNum,claimAttach,arrayFileNew);
			if(path!=null) {
				OpenCopy(owner,path,claimAttach.DisplayedFileName);
			}
		}

		///<summary>An image that was sent to the clearinghouse and kept with the patient's images.</summary>
		public static void OpenSent(IWin32Window owner,long patNum,long claimNum,ClaimAttach claimAttach) {
			string? path=null;
			if(!TryRun(owner,Lan.g(nameof(ClaimAttachL),"Reading the file..."),Lan.g(nameof(ClaimAttachL),"The attachment could not be read."),
				() => path=ClaimAttachPictureReads.MakeCopyOfSent(patNum,claimNum,claimAttach)))
			{
				return;
			}
			if(path==null) {
				MessageBox.Show(owner,Lan.g(nameof(ClaimAttachL),"File no longer exists."));
				return;
			}
			OpenCopy(owner,path,"");
		}

		///<summary>displayedFileName: the copy gets this name, which the other program shows. It can come from anywhere, so only a plain name is used, as FileAtoZ.OpenFile does.</summary>
		private static void OpenCopy(IWin32Window owner,string path,string displayedFileName) {
			try {
				string cleanName=displayedFileName=="" ? "" : ODFileUtils.CleanFileName(displayedFileName);
				if(PathInside.IsFileName(cleanName) && Path.GetExtension(cleanName).Equals(Path.GetExtension(path),StringComparison.OrdinalIgnoreCase)) {
					string pathNamed=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),cleanName);
					try {
						File.Copy(path,pathNamed,overwrite:true);
						path=pathNamed;
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//another program has the copy of before
						ApiLog.Write("Claim attachments: the copy keeps its own name: "+ex.GetType().Name);
					}
				}
				ODFileUtils.ShellOpen(path);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//no program opens it, or the system refused
				ApiLog.Write("Claim attachments: not opened: "+ex.GetType().Name);
				MessageBox.Show(owner,Lan.g(nameof(ClaimAttachL),"Could not open the attachment."));
			}
		}
	}
}
