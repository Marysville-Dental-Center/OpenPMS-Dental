// The window Share with Patient without its window (docs/specs/share-images.md, section 6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.ImageShares {
	///<summary>Used on the window's thread alone.</summary>
	public sealed class SharePatientModel {
		///<summary>So many in one save: the specification's limit.</summary>
		public const int ItemsMax=100;
		private readonly IImageSharing _imageSharing;
		private readonly List<Item> _listItems;
		private (List<ShareItem> listItems,bool isNotify,Guid key)? _unanswered;

		public sealed class Item {
			public ImageToShare ImageToShare { get; internal set; }=null!;
			public string Caption { get; set; }="";
			///<summary>Of the picture that the person has seen; "" while it is not there. Without it nothing is shared.</summary>
			public string SourceVersion { get; internal set; }="";
			///<summary>What the patient sees of it now, or null.</summary>
			public SharedImage? Shared { get; internal set; }
			///<summary>Why the patient can't get it, in the server's words, or "".</summary>
			public string Refusal { get; internal set; }="";
		}

		public SharePatient Patient { get; }
		public IReadOnlyList<PortalReader> Readers { get; }
		public IReadOnlyList<Item> Items => _listItems;
		///<summary>Who may only end a sharing opens the window for that.</summary>
		public ShareRights Rights { get; }
		public bool IsBusy { get; private set; }

		public SharePatientModel(SharePatient sharePatient,IReadOnlyList<PortalReader> listPortalReaders,IReadOnlyList<ImageToShare> listImagesToShare,IImageSharing imageSharing,
			IReadOnlyList<SharedImage>? listShares=null,ShareRights? shareRights=null)
		{
			if(listImagesToShare.Count==0 || listImagesToShare.Count>ItemsMax) {
				throw new ArgumentOutOfRangeException(nameof(listImagesToShare));
			}
			Patient=sharePatient;
			Readers=listPortalReaders;
			_imageSharing=imageSharing;
			Rights=shareRights??new ShareRights(true,true,true);
			_listItems=listImagesToShare.Select(x => new Item { ImageToShare=x,
				Shared=listShares?.FirstOrDefault(y => !y.IsEnded && ((x.DocNum!=0 && y.DocNum==x.DocNum) || (x.MountNum!=0 && y.MountNum==x.MountNum))) }).ToList();
			_listItems.ForEach(x => x.Caption=x.Shared?.Caption??"");
		}

		///<summary>The picture of an item was shown to the person.</summary>
		public void TakePicture(Item item,string sourceVersion) {
			item.SourceVersion=sourceVersion;
			item.Refusal="";
		}

		public void TakeRefusal(Item item,string text) {
			item.SourceVersion="";
			item.Refusal=text;
		}

		///<summary>Only what the person has seen is shared: every picture has to be there.</summary>
		public bool CanShare => Rights.CanShare && !IsBusy && _listItems.All(x => x.SourceVersion!="");

		///<summary>An item has arrows or texts on it, which the patient doesn't get: "" when none has.</summary>
		public string GetDrawingsNote() {
			return _listItems.Any(x => x.ImageToShare.HasDrawings) ? Lans.g("ImageShares","Arrows and text drawn on an image are not in the picture that the patient gets.") : "";
		}

		public List<ShareItem> GetItems() {
			return _listItems.Select(x => new ShareItem(ShareDo.Share) { DocNum=x.ImageToShare.DocNum,MountNum=x.ImageToShare.MountNum,Caption=x.Caption.Trim(),SourceVersion=x.SourceVersion }).ToList();
		}

		///<summary>The patient does not see it any more. False when it was not shared.</summary>
		public async Task<bool> StopAsync(Item item,CancellationToken cancellationToken) {
			if(IsBusy || item.Shared==null) {
				return false;
			}
			IsBusy=true;
			try {
				await _imageSharing.SaveAsync(Patient.PatNum,new[] { new ShareItem(ShareDo.Stop) { ShareNum=item.Shared.ShareNum } },false,Guid.NewGuid(),cancellationToken);//ending twice changes nothing
				item.Shared=null;
				return true;
			}
			finally {
				IsBusy=false;
			}
		}

		///<summary>Null when nothing was sent. An image that changed meanwhile ends with SourceChangedException: its picture has to be seen again.</summary>
		public async Task<SharesSaved?> ShareAsync(bool isNotify,CancellationToken cancellationToken) {
			if(!CanShare) {
				return null;
			}
			List<ShareItem> listShareItems=GetItems();
			if(_unanswered==null || _unanswered.Value.isNotify!=isNotify || !_unanswered.Value.listItems.SequenceEqual(listShareItems)) {
				_unanswered=(listShareItems,isNotify,Guid.NewGuid());
			}
			IsBusy=true;
			try {
				SharesSaved sharesSaved=await _imageSharing.SaveAsync(Patient.PatNum,listShareItems,isNotify,_unanswered.Value.key,cancellationToken);
				_unanswered=null;
				return sharesSaved;
			}
			catch(SourceChangedException) {
				_unanswered=null;
				_listItems.ForEach(x => x.SourceVersion="");
				throw;
			}
			finally {
				IsBusy=false;
			}
		}
	}
}
