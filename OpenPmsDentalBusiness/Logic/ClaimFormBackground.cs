// READS-FILES (docs/specs/api-practice-files.md): the background picture of a claim form that is not built into the program: through the OpenPMS API, or from the root of the program's shared folder;
// and how large it is drawn, the same in the setup, in the setup's print and on a claim.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	public static class ClaimFormBackground {
		///<summary>Built into the program.</summary>
		public const string BuiltIn="1500_02_12.gif";

		///<summary>Fetches the form's pictures beforehand, so that drawing asks nobody.</summary>
		public static void Load(ClaimForm claimForm) {
			if(PracticeFiles.IsOn() && claimForm?.Items!=null) {
				PracticeFiles.Load(PracticeFolder.ClaimForms,claimForm.Items.Select(x => x.ImageFileName).Where(x => !string.IsNullOrEmpty(x) && x!=BuiltIn && !ClaimFormItems.IsUnshippedBackground(x)));
			}
		}

		///<summary>The picture for a page that is printed. Null when it isn't there or is no picture. The caller disposes it.</summary>
		public static Image? Open(ClaimFormItem claimFormItem) {
			StoredPracticeFile? storedPracticeFile=PracticeFiles.Find(PracticeFolder.ClaimForms,claimFormItem.ImageFileName);
			if(storedPracticeFile!=null) {
				return storedPracticeFile.OpenBitmap();
			}
			string? path=StoredFiles.TryGetClaimFormImagePath(claimFormItem);
			return path==null || !FileAtoZ.Exists(path) ? null : FileAtoZ.GetImage(path);
		}

		///<summary>The picture for the setup's window, from the program's own folder or cloud store; a metafile stays one. Null when it isn't there. actionWait: runs a download and shows that it waits. The
		///caller disposes it.</summary>
		public static Image? OpenOwn(ClaimFormItem claimFormItem,Action<Action> actionWait) {
			string? path=StoredFiles.TryGetClaimFormImagePath(claimFormItem);
			if(path==null) {
				return null;
			}
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				return File.Exists(path) ? PictureFile.OpenAnyImage(path) : null;
			}
			if(!CloudStorage.IsCloudStorage) {
				return null;
			}
			byte[]? arrayBytes=null;
			actionWait(() => arrayBytes=CloudStorage.Download(ImageStore.GetPreferredAtoZpath(),claimFormItem.ImageFileName));
			if(arrayBytes==null || arrayBytes.Length==0) {
				return null;
			}
			return Image.FromStream(new MemoryStream(arrayBytes));//the picture reads it as long as it lives; it holds nothing to dispose
		}

		///<summary>In hundredths of an inch. A .gif fills the item, a metafile is as large as it says, and any other picture is as large as its resolution makes it. Capital letters in the name make no
		///difference.</summary>
		public static SizeF GetSize(Image image,ClaimFormItem claimFormItem) {
			switch(Path.GetExtension(claimFormItem.ImageFileName).ToLowerInvariant()) {
				case ".gif":
					return new SizeF(claimFormItem.Width,claimFormItem.Height);
				case ".emf":
				case ".wmf":
					return new SizeF(image.Width,image.Height);
				default:
					return new SizeF((int)(image.Width/image.HorizontalResolution*100),(int)(image.Height/image.VerticalResolution*100));
			}
		}
	}
}
