// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4): the other image of an X-ray that is kept twice, as Image Info names it, through the OpenPMS API: DocumentPairs.GetLink.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbDocumentPair=OpenPmsDentalBusiness.DocumentPair;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class ImagePairReads {
		private const int LIMIT=1000;

		///<summary>The pairs that one of these images is in: DocumentPairs.GetForDocs. Throws ApiException.</summary>
		public static List<DbDocumentPair> GetForDocs(IReadOnlyCollection<long> listDocNums) {
			Dictionary<long,DbDocumentPair> dictPairs=new Dictionary<long,DbDocumentPair>();//both images of a pair can be in the question, in two parts of it
			foreach(long[] arrayDocNums in listDocNums.Where(x => x>0).Distinct().Chunk(ApiTransport.ValuesPerCall)) {
				string docNums=string.Join(",",arrayDocNums.Select(x => x.ToString(CultureInfo.InvariantCulture)));
				for(int offset=0;;) {
					DocumentPairList documentPairList=ImagesCalls.Read<DocumentPairList>(ApiOperations.ListDocumentPairs,null,("DocNums",docNums),("Limit",LIMIT.ToString(CultureInfo.InvariantCulture)),
						("Offset",offset.ToString(CultureInfo.InvariantCulture))).Value!;
					documentPairList.Items.ForEach(x => dictPairs[x.DocumentPairNum??0]=ToRow(x));
					offset+=documentPairList.Items.Count;
					if(documentPairList.Next==null || documentPairList.Items.Count==0) {
						break;
					}
				}
			}
			return dictPairs.Values.OrderBy(x => x.DocumentPairNum).ToList();
		}

		///<summary>Null when the image has no pair. One question, and a second one for the other image. Throws ApiException.</summary>
		public static DocumentPairLink? GetLink(DbDocument document) {
			if(document.DocNum<=0) {
				return null;
			}
			ApiDocumentPair? apiDocumentPair=ImagesCalls.Read<DocumentPairList>(ApiOperations.ListDocumentPairs,null,("DocNums",document.DocNum.ToString(CultureInfo.InvariantCulture)))
				.Value!.Items.OrderBy(x => x.DocumentPairNum).FirstOrDefault();
			if(apiDocumentPair==null) {
				return null;
			}
			DbDocumentPair documentPair=ToRow(apiDocumentPair);
			bool isOriginal=documentPair.DocNumOriginal==document.DocNum;
			long docNumOther=isOriginal ? documentPair.DocNumDisplay : documentPair.DocNumOriginal;
			ImageViewData? imageViewData=docNumOther<=0 ? null : ImageViewReads.Get(docNumOther,0,document.PatNum);
			DbDocument? documentOther=imageViewData?.Document;
			if(documentOther==null || documentOther.PatNum!=document.PatNum) {
				return new DocumentPairLink { Pair=documentPair,IsOriginal=isOriginal,IsBroken=true };
			}
			DocumentViewPlace? documentViewPlace=imageViewData!.Place;
			return new DocumentPairLink {
				Pair=documentPair,
				IsOriginal=isOriginal,
				DocumentOther=documentOther,
				PlaceOther=documentViewPlace==null ? null : Tuple.Create(documentViewPlace.Description??"",Math.Max(0,documentViewPlace.ItemOrder)),
			};
		}

		private static DbDocumentPair ToRow(ApiDocumentPair apiDocumentPair) {
			return new DbDocumentPair {
				DocumentPairNum=apiDocumentPair.DocumentPairNum??0,
				DocNumOriginal=apiDocumentPair.DocNumOriginal??0,
				DocNumDisplay=apiDocumentPair.DocNumDisplay??0,
				CaptureId=apiDocumentPair.CaptureId??"",
				Rendering=apiDocumentPair.Rendering??"",
				Adjustments=apiDocumentPair.Adjustments??"",
				ImagingDeviceNum=apiDocumentPair.ImagingDeviceNum??0,
				DateTCreated=apiDocumentPair.DateTCreated==null ? DateTime.MinValue : PracticeClock.FromApi(apiDocumentPair.DateTCreated.Value),
			};
		}
	}
}
