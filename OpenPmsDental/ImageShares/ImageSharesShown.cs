// What the Imaging module knows of a patient's shared images and before and afters, made from its answer (the part Shares of getImagesModule).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental.ImageShares {
	public sealed class ImageSharesShown {
		public BeforeAfterData Data { get; }

		public ImageSharesShown(BeforeAfterData beforeAfterData) {
			Data=beforeAfterData;
		}

		///<summary>Null for an answer without the part: a server without the feature.</summary>
		public static ImageSharesShown? From(ImagesModuleData imagesModuleData) {
			if(imagesModuleData.Shares==null || imagesModuleData.Comparisons==null || imagesModuleData.PortalReaders==null) {
				return null;
			}
			string GetName(long patNum) {
				return imagesModuleData.Family.ListPats.FirstOrDefault(x => x.PatNum==patNum)?.GetNameFLnoPref()??"";
			}
			Patient patient=imagesModuleData.Patient;
			int? age=patient.Birthdate.Year<1880 ? (int?)null : patient.Age;
			return new ImageSharesShown(new BeforeAfterData(new SharePatient(patient.PatNum,GetName(patient.PatNum),age),ApiImageSharing.ToReaders(imagesModuleData.PortalReaders,GetName),
				imagesModuleData.Comparisons.Select(ApiImageSharing.ToComparison).ToList(),imagesModuleData.Shares.Select(x => ApiImageSharing.ToShared(x,GetName)).ToList()));
		}

		private SharedImage? GetNow(long docNum,long mountNum) {
			return Data.Shares.FirstOrDefault(x => !x.IsEnded && ((docNum!=0 && x.DocNum==docNum) || (mountNum!=0 && x.MountNum==mountNum)));
		}

		private SharedImage? GetNow(Comparison comparison) {
			return Data.Shares.FirstOrDefault(x => !x.IsEnded && x.ComparisonNum==comparison.ComparisonNum);
		}

		private static string ToMark(SharedImage? sharedImage) {
			return sharedImage==null ? "" : (sharedImage.Looks>0 ? Lans.g("ImageShares","Seen") : Lans.g("ImageShares","Shared"));
		}

		///<summary>"Shared", "Seen" once somebody has opened it, or "".</summary>
		public string GetMark(long docNum,long mountNum) {
			return ToMark(GetNow(docNum,mountNum));
		}

		///<summary>By itself, or as one side of a before and after that the patient sees.</summary>
		public bool IsShared(long docNum,long mountNum) {
			return GetNow(docNum,mountNum)!=null || (docNum!=0 && Data.Comparisons.Any(x => (x.Before.DocNum==docNum || x.After.DocNum==docNum) && GetNow(x)!=null));
		}

		///<summary>Whether the patient sees any of it: an image by itself, a mount, or a before and after that one of the images is a side of.</summary>
		public bool IsAnyShared(IEnumerable<long> enumerableDocNums,long mountNum) {
			return (mountNum!=0 && IsShared(0,mountNum)) || enumerableDocNums.Any(x => IsShared(x,0));
		}

		///<summary>What is gone with a delete or a move: of a mount everything in it, or the one image that is chosen there. mountNum goes along in both cases, as the patient sees a mount with every image in it.</summary>
		public static List<long> GetLeaving(IReadOnlyList<long> listDocNumsInMount,int idxSelected,bool isWholeMount) {
			return !isWholeMount && idxSelected>=0 && idxSelected<listDocNumsInMount.Count && listDocNumsInMount[idxSelected]!=0 ? new List<long> { listDocNumsInMount[idxSelected] }
				: listDocNumsInMount.Where(x => x!=0).ToList();
		}

		///<summary>The finished ones for the head of the list, the newest first: one row for each set.</summary>
		public List<(long comparisonNum,string text,string mark)> GetAbove() {
			return Data.Comparisons.GroupBy(x => x.SetNum==0 ? (0L,x.ComparisonNum) : (x.SetNum,0L)).Select(x => x.ToList()).OrderByDescending(x => x[0].After.DateCreated??DateTime.MinValue).Select(x => {
				Comparison comparison=x[0];
				string text=(comparison.After.DateCreated==null ? "" : comparison.After.DateCreated.Value.ToShortDateString()+": ")+comparison.Title+(x.Count>1 ? " ("+x.Count.ToString(CultureInfo.CurrentCulture)+")" : "");
				string mark=ToMark(x.Select(GetNow).FirstOrDefault(y => y!=null));
				if(mark=="" && x.All(y => y.State==ComparisonState.ToLookAt)) {
					mark=Lans.g("ImageShares","To look at");
				}
				return (comparison.ComparisonNum,text,mark);
			}).ToList();
		}
	}
}
