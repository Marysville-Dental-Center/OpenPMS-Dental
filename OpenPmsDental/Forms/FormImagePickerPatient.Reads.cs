// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4): the image picker read through the OpenPMS API (ImagePickerReads).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FormImagePickerPatient {
		///<summary>What the image is chosen for. Set it before the window opens; it is used only while images are read through the OpenPMS API.</summary>
		public ImageAccess? Access;
		private ImagePickerReads? _imagePickerReads;
		private ScreenNoticePanel? _screenNoticePanel;

		private void LoadRouted() {
			_imagePickerReads=new ImagePickerReads(this,LayoutManager,imageSelector,elementHostImageSelector,pictureBox,PatientCur,
				Access??throw new InvalidOperationException("Set Access: what the image is chosen for."),() => imageSelector.LoadExpandedPrefs(),ReadBitmap);
			_screenNoticePanel=_imagePickerReads.NoticePanel;
			EnumImageNodeType nodeType=MountNumSelected!=0 ? EnumImageNodeType.Mount : EnumImageNodeType.Document;
			_imagePickerReads.Run(() => _imagePickerReads.FillTree(nodeType,nodeType==EnumImageNodeType.Mount ? MountNumSelected : DocNumSelected));
		}

		private void SelectionChangedRouted() {
			_imagePickerReads!.Run(_imagePickerReads.FillImage);
		}

		///<summary>On a background thread.</summary>
		private Bitmap? ReadBitmap(EnumImageNodeType nodeType,long key) {
			return nodeType==EnumImageNodeType.Mount ? ImageFiles.GetBitmapOfMount(key,PatientCur,isForScreen:true) : ImageFiles.GetBitmapOfDocument(key,PatientCur.PatNum,isForScreen:true);
		}
	}
}
