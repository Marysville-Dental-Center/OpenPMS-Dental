// Opens the window Before and After, from the Imaging module and from a completed procedure in the Chart (docs/specs/share-images.md, sections 3 and 4).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental.ImageShares {
	public static class BeforeAfterL {
		private static bool Has(EnumPermType enumPermType) {
			return Security.IsAuthorized(enumPermType,suppressMessage:true);
		}

		///<summary>The program's look at the rights; the server asks again.</summary>
		public static ShareRights GetRights() {
			bool canShare=Has(EnumPermType.ImageShare);
			//Ending a sharing has no date limit: that the right is there counts.
			return new ShareRights(canShare,canShare || Security.IsAuthorized(EnumPermType.ImageEdit,DateTime.Now,suppressMessage:true),canShare || Has(EnumPermType.ImageCreate));
		}

		///<summary>To make one: Image Create, or the right to share. To look at one the module's is enough. Says what is missing.</summary>
		public static bool IsAuthorized(bool isToLook=false) {
			return Security.IsAuthorized(EnumPermType.ImagingModule) && (isToLook || Has(EnumPermType.ImageShare) || Security.IsAuthorized(EnumPermType.ImageCreate));
		}

		///<summary>That one with the other views of its set, in the order of the answer; null when it is gone.</summary>
		public static BeforeAfterData? GetWithItsSet(BeforeAfterData beforeAfterData,long comparisonNum,out int idx) {
			idx=0;
			Comparison? comparison=beforeAfterData.Comparisons.FirstOrDefault(x => x.ComparisonNum==comparisonNum);
			if(comparison==null) {
				return null;
			}
			List<Comparison> listComparisons=comparison.SetNum==0 ? new List<Comparison> { comparison } : beforeAfterData.Comparisons.Where(x => x.SetNum==comparison.SetNum).ToList();
			idx=listComparisons.IndexOf(comparison);
			return new BeforeAfterData(beforeAfterData.Patient,beforeAfterData.Readers,listComparisons,beforeAfterData.Shares);
		}

		///<summary>An ordinary window, beside the main one.</summary>
		public static void Open(BeforeAfterData beforeAfterData,int idx,IImageSharing imageSharing) {
			FormBeforeAndAfter formBeforeAndAfter=new FormBeforeAndAfter(new BeforeAfterModel(beforeAfterData,GetRights(),imageSharing,idx),imageSharing);
			formBeforeAndAfter.Show();//Windows Forms disposes it when it closes
		}

		///<summary>From outside the Imaging module: what there is of the patient is read first.</summary>
		public static async void ReadAndOpen(Control control,long patNum,long comparisonNum) {
			if(!IsAuthorized(isToLook:true)) {
				return;
			}
			try {
				ImagesModuleData imagesModuleData=await Task.Run(() => ImageShareCalls.ReadShares(patNum));
				if(control.IsDisposed) {
					return;
				}
				ImageSharesShown? imageSharesShown=ImageSharesShown.From(imagesModuleData);
				int idx=0;
				BeforeAfterData? beforeAfterData=imageSharesShown==null ? null : GetWithItsSet(imageSharesShown.Data,comparisonNum,out idx);
				if(beforeAfterData==null) {
					MsgBox.Show(Lans.g("ImageShares","This before and after is not there any more."));
					return;
				}
				Open(beforeAfterData,idx,new ApiImageSharing());
			}
			catch(Exception ex) {
				ShareLog.Write("A before and after was not opened",ex,comparisonNum);
				if(!control.IsDisposed) {
					MsgBox.Show(ex.Message);
				}
			}
		}
	}
}
