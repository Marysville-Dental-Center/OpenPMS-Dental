// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): Edit Claim's attachments while claims are read through the OpenPMS API: a new file is given to the API when it is attached, and is opened from here
// until the claim is saved; the others are read from the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using OpenPmsDentalBusiness;
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		///<summary>By stored name: the files that were attached in this window. The claim that the API keeps does not name them before it is saved.</summary>
		private readonly Dictionary<string,byte[]> _dictAttachFilesNew=new Dictionary<string,byte[]>();

		///<summary>arrayFile: null while the attachments folder is used.</summary>
		private void Reads_KeepAttachFile(ClaimAttach claimAttach,byte[]? arrayFile) {
			if(arrayFile!=null) {
				_dictAttachFilesNew[claimAttach.ActualFileName]=arrayFile;
			}
		}

		private byte[]? Reads_GetAttachFileNew(ClaimAttach claimAttach) {
			return _dictAttachFilesNew.GetValueOrDefault(claimAttach.ActualFileName??"");
		}

		private string? Reads_MakeAttachCopy(ClaimAttach claimAttach) {
			return ClaimAttachL.MakeCopy(this,_claim.ClaimNum,claimAttach,Reads_GetAttachFileNew(claimAttach));
		}

		///<summary>False: not attached, which was said, or cancelled.</summary>
		private bool Reads_AddAttachment(byte[] arrayFile,string extension,string displayedFileName) {
			if(!ClaimAttachL.TryGive(this,_claim.ClaimNum,displayedFileName,extension,arrayFile,out string actualFileName)) {
				return false;
			}
			ClaimAttach claimAttach=new ClaimAttach { DisplayedFileName=displayedFileName,ActualFileName=actualFileName };
			_claim.Attachments.Add(claimAttach);
			_typedEditWatch?.MarkChanged();
			Reads_KeepAttachFile(claimAttach,arrayFile);
			return true;
		}

		private void Reads_AttachPerio() {
			using Bitmap bitmap=GetPerioAttachmentBitmap(_patient);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Jpeg);
			if(Reads_AddAttachment(memoryStream.ToArray(),".jpg",Lan.g(this,"PerioChart.jpg"))) {
				FillAttachments();
			}
		}
	}
}
