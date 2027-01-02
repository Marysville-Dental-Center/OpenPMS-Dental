// What a patient sees of the images, and before and afters (docs/specs/share-images.md): the calls. What the windows make of the answers is OpenPmsDental.ImageShares' (ApiImageSharing).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>All of it waits for the answer: for background threads. Throws ApiException.</summary>
	public static class ImageShareCalls {
		public const string PathFeature="/imageshares";
		public const string Feature="ImageShares";
		///<summary>Parts of getImagesModule.</summary>
		public const string PartShares="Shares";
		public const string PartComparison="Comparison";
		///<summary>409: the image looks different from the picture that somebody saw.</summary>
		public const string CodeSourceChanged="source_changed";
		///<summary>Large enough for a big screen, and small enough to move smoothly.</summary>
		private const int _longestToLookAt=2048;
		private const int _bytesMax=64*1024*1024;
		///<summary>Drawing a mount, or lining two images up, can take the server some seconds.</summary>
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(60);
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		///<summary>Whether the server has it, by what it listed when somebody signed in; asked without a call. Where it is not, nothing of it is in the program (docs/specs/share-images.md, section 4).</summary>
		public static bool IsServed() {
			if(FuncIsServedOverride!=null) {
				return FuncIsServedOverride();
			}
			return ImagesCalls.IsOn() && IsServed(ApiConnection.GetCapabilities());
		}

		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,PathFeature,Feature) && ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.SaveImageShares.OperationId });
		}

		///<summary>What two images would make, lined up by the server. places: none, or for each place that a person marked x and y in the first and x and y in the second, in parts of the whole picture.</summary>
		public static ImageComparison LineUp(long patNum,long docNumFirst,long docNumSecond,IReadOnlyList<(double xFirst,double yFirst,double xSecond,double ySecond)> places) {
			List<(string name,string value)> listQuery=new List<(string name,string value)> { ("Parts",PartComparison),("CompareDocNums",ToText(docNumFirst)+","+ToText(docNumSecond)) };
			if(places.Count>0) {
				listQuery.Add(("ComparePoints",string.Join(",",places.SelectMany(x => new[] { x.xFirst,x.yFirst,x.xSecond,x.ySecond }).Select(ToText))));
			}
			ImagesModule imagesModule=ImagesCalls.Read<ImagesModule>(ApiOperations.GetImagesModule,ImagesCalls.Path("PatNum",patNum),listQuery.ToArray()).Value!;
			return imagesModule.Comparison??throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.GetImagesModule.OperationId,PartComparison);
		}

		///<summary>What is shared and the before and afters of a patient, for who isn't in the Imaging module.</summary>
		public static ImagesModuleData ReadShares(long patNum) {
			ImagesModuleQuestion imagesModuleQuestion=new ImagesModuleQuestion(patNum,isWithShares:true);
			return new ImagesModuleData(imagesModuleQuestion,GetJson(imagesModuleQuestion.MakeCall()));
		}

		private static JsonObject GetJson(ApiCall apiCall) {
			return SetupListCalls.Send<JsonObject>(apiCall).Value!;
		}

		///<summary>The views to take again, in the order in which they were taken last time. The server works them out only for this part: asked when the camera is opened, not before.</summary>
		public static IReadOnlyList<ImageViewToTake> ReadViews(long patNum) {
			return (IReadOnlyList<ImageViewToTake>?)ImagesCalls.Read<ImagesModule>(ApiOperations.GetImagesModule,ImagesCalls.Path("PatNum",patNum),("Parts","Capture")).Value!.Capture?.Views??Array.Empty<ImageViewToTake>();
		}

		///<summary>A picture that the server draws, never the stored file, and its version. mountNum: a whole mount instead of an image. drawn: ImageDrawnFor.</summary>
		public static (byte[] bytes,string eTag) Draw(long docNum,long mountNum,string drawn,CancellationToken cancellationToken) {
			if(!IsServed()) {
				throw new InvalidOperationException("This server would answer with the file itself.");
			}
			ApiOperation apiOperation=mountNum>0 ? ApiOperations.GetMountThumbnail : ApiOperations.GetDocumentFile;
			ApiCall apiCall=new ApiCall(apiOperation) { PathValues=mountNum>0 ? ImagesCalls.Path("MountNum",mountNum) : ImagesCalls.Path("DocNum",docNum),Timeout=_timeout,
				Query=new[] { KeyValuePair.Create("Drawn",drawn),KeyValuePair.Create("Longest",_longestToLookAt.ToString(CultureInfo.InvariantCulture)) } };
			cancellationToken.ThrowIfCancellationRequested();
			using MemoryStream memoryStream=new MemoryStream();
			ApiFileAnswer apiFileAnswer=SetupListCalls.GetSession().SendForFile(apiCall,memoryStream,_bytesMax);
			return (memoryStream.ToArray(),apiFileAnswer.ETag);
		}

		///<summary>All or none. saved: the same object for the same press, so that one that was not answered does nothing twice (ImagesCalls.Save).</summary>
		public static ImageSharesSaved Save(object saved,SaveImageSharesRequest saveImageSharesRequest) {
			return ImagesCalls.Save<ImageSharesSaved>(saved,ApiOperations.SaveImageShares,Procs.ProcedureCalls.ToBody(saveImageSharesRequest),what:"before and after",timeout:_timeout).Value!;
		}

		private static string ToText(long num) {
			return num.ToString(CultureInfo.InvariantCulture);
		}

		private static string ToText(double part) {
			return part.ToStringNetFx("0.#####",CultureInfo.InvariantCulture);
		}
	}
}
