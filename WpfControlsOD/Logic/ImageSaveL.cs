// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md): a save of an image or a mount that a window shows, where somebody may have deleted it on another computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public enum EnumImageSaved {
		Saved,
		///<summary>Nothing was saved, and why was shown: the window stays open.</summary>
		Refused,
		///<summary>The image or mount is gone, and that was shown: nothing is left to save, so the window closes and the list is filled again.</summary>
		Gone,
	}

	public static class ImageSaveL {
		///<summary>READS-IMAGES: an action reads the image's record again before it asks or saves. False when it could not be read, and why was shown: nothing was done.</summary>
		public static bool TryRead(Action actionRead) {
			return SetupListsL.TrySave(actionRead);
		}

		///<summary>READS-IMAGES: reads in the background for a window that goes on meanwhile, and comes back on the window's thread. textFailed: why there is nothing, "" when it was read.</summary>
		public static async Task<(T? value,string textFailed)> TryReadAsync<T>(Func<T?> funcRead) where T:class {
			try {
				return (await Task.Run(funcRead),"");
			}
			catch(ApiException ex) {
				return (null,SetupListsL.GetText(ex));
			}
			catch(Exception ex) when(IsOfFile(ex)) {
				return (null,ex.Message);
			}
		}

		///<summary>What a file that is damaged, or a folder that is full or locked, ends in.</summary>
		public static bool IsOfFile(Exception exception) {
			return exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is OutOfMemoryException || exception is ExternalException;
		}

		///<summary>READS-IMAGES: a copy that cannot be changed, in the program that opens this kind of file: what is saved there would not come back. Read behind a window that says so, with
		///ImageAccess.Current.</summary>
		public static void OpenCopy(Document document) {
			string? path=null;
			Exception? exception=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lang.g("ImageSaveL","Reading the file...");
			ImageAccess? imageAccess=ImageAccess.Current;
			progressWin.ActionMain=() => {
				using IDisposable access=ImageAccess.Use(imageAccess);
				try {
					path=ImageFiles.MakeCopy(document,isReadOnly:true);
				}
				catch(Exception ex) when(ex is ApiException || IsOfFile(ex)) {
					exception=ex;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(exception!=null || path==null) {
				MsgBox.Show(exception?.Message??Lang.g("ImageSaveL","File not found")+": "+document.FileName);
				return;
			}
			ODFileUtils.ShellOpen(path);
		}

		///<summary>As SetupListsL.TrySave.</summary>
		public static EnumImageSaved Save(Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			bool isGone=false;
			bool isSaved=SetupListsL.TrySave(() => {
				try {
					actionSave();
				}
				catch(ApiDeletedElsewhereException) {
					isGone=true;
					throw;
				}
			},row,rowOld);
			return isSaved ? EnumImageSaved.Saved : isGone ? EnumImageSaved.Gone : EnumImageSaved.Refused;
		}
	}
}
