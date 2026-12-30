// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4; docs/specs/api-reads.md, section 15): everything a screen shows with one image or one mount from getDocumentView and getMountView, in one answer: the
// rows, the drawings, the filters, the pair, how far an analysis is, the slots and their guides. The answer has facts; here they are made into the rows that the database gives, so that the screen draws the same
// either way. The picture itself is a file (ImageFiles).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Pearl;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbDocumentAdjust=OpenPmsDentalBusiness.DocumentAdjust;
using DbImageDraw=OpenPmsDentalBusiness.ImageDraw;
using DbMount=OpenPmsDentalBusiness.Mount;
using DbMountItem=OpenPmsDentalBusiness.MountItem;
using DbMountItemGuide=OpenPmsDentalBusiness.MountItemGuide;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What an image is chosen for, by the specification's names.</summary>
	public enum ImageChosenFor {
		Sheet,
		Email,
		Task,
		Claim,
		Medications,
		///<summary>Only by a server that lists the feature ProcedureImages on /patients (ClaimAttachPictureReads).</summary>
		Procedure,
	}

	///<summary>The words with which a list to choose from (getImagesToChoose) and the images in it are opened by somebody who need not have the Images module. Two are equal when they say the same.</summary>
	public sealed class ImageAccess:IEquatable<ImageAccess> {
		private static readonly AsyncLocal<ImageAccess?> _asyncLocal=new AsyncLocal<ImageAccess?>();
		public ImageChosenFor For { get; }
		public long PatNum { get; }
		///<summary>The stored sheet, task or claim; 0 for a new one, and for what has none.</summary>
		public long Key { get; }
		///<summary>Of a dashboard's layout, for the pictures that it shows of the patient now; 0 for a list to choose from.</summary>
		public long SheetDefNum { get; private set; }

		///<summary>With the right to the layout.</summary>
		public static ImageAccess OfDashboard(long sheetDefNum,long patNum) {
			return new ImageAccess(ImageChosenFor.Sheet,patNum) { SheetDefNum=sheetDefNum };
		}

		public ImageAccess(ImageChosenFor imageChosenFor,long patNum,long key=0) {
			For=imageChosenFor;
			PatNum=patNum;
			Key=key;
		}

		///<summary>What the images' files and views are asked with here and in the work begun here. Null: as in the module.</summary>
		public static ImageAccess? Current => _asyncLocal.Value;

		///<summary>Until it is disposed, files and views are asked for with this access.</summary>
		public static IDisposable Use(ImageAccess? imageAccess) {
			return new Scope(imageAccess);
		}

		private sealed class Scope:IDisposable {
			private readonly ImageAccess? _imageAccessOuter;

			public Scope(ImageAccess? imageAccess) {
				_imageAccessOuter=_asyncLocal.Value;
				_asyncLocal.Value=imageAccess;
			}

			public void Dispose() {
				_asyncLocal.Value=_imageAccessOuter;
			}
		}

		///<summary>isPatNumInPath: of the list, whose patient is in the path.</summary>
		internal List<KeyValuePair<string,string>> ToQuery(bool isPatNumInPath=false) {
			if(SheetDefNum>0) {
				return new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(SheetDefNum),ToText(SheetDefNum)),KeyValuePair.Create(nameof(PatNum),ToText(PatNum)) };
			}
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create("For",For.ToString()) };
			if(!isPatNumInPath) {
				listQuery.Add(KeyValuePair.Create(nameof(PatNum),ToText(PatNum)));
			}
			string? name=For switch {
				ImageChosenFor.Sheet => "SheetNum",
				ImageChosenFor.Task => "TaskNum",
				ImageChosenFor.Claim => "ClaimNum",
				_ => null,
			};
			if(name!=null && Key>0) {
				listQuery.Add(KeyValuePair.Create(name,ToText(Key)));
			}
			return listQuery;
		}

		private static string ToText(long number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}

		public bool Equals(ImageAccess? other) {
			return other!=null && For==other.For && PatNum==other.PatNum && Key==other.Key && SheetDefNum==other.SheetDefNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ImageAccess);
		}

		public override int GetHashCode() {
			return HashCode.Combine(For,PatNum,Key,SheetDefNum);
		}
	}

	///<summary>The question for one image or one mount. Two are equal when they ask the same.</summary>
	public sealed class ImageViewQuestion:IApiScreenAsked,IEquatable<ImageViewQuestion> {
		///<summary>One of the two is 0.</summary>
		public long DocNum { get; }
		public long MountNum { get; }
		///<summary>The patient whose images are shown: what events are compared with.</summary>
		public long PatNum { get; }
		public ImageAccess? Access { get; }

		public ImageViewQuestion(long docNum,long mountNum,long patNum,ImageAccess? imageAccess=null) {
			if((docNum>0)==(mountNum>0)) {
				throw new ArgumentException("An image or a mount.",nameof(docNum));
			}
			DocNum=docNum;
			MountNum=mountNum;
			PatNum=patNum;
			Access=imageAccess;
		}

		public ApiCall MakeCall() {
			return new ApiCall(DocNum>0 ? ApiOperations.GetDocumentView : ApiOperations.GetMountView) {
				PathValues=DocNum>0 ? ImagesCalls.Path(nameof(DocNum),DocNum) : ImagesCalls.Path(nameof(MountNum),MountNum),Query=Access?.ToQuery().ToArray() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest((Access?.ToQuery()??new List<KeyValuePair<string,string>>()).Select(x => x.Key),key:DocNum>0 ? DocNum : MountNum);
		}

		public bool Equals(ImageViewQuestion? other) {
			return other!=null && DocNum==other.DocNum && MountNum==other.MountNum && PatNum==other.PatNum && Equals(Access,other.Access);
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ImageViewQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(DocNum,MountNum,PatNum,Access);
		}
	}

	///<summary>The other image of an X-ray that is kept twice, as an answer tells it.</summary>
	public sealed class ImageViewPair {
		public long DocNum { get; }
		///<summary>The other image is the 16-bit original, and the one shown the working image; or the other way round.</summary>
		public bool IsOriginal { get; }
		///<summary>It is missing or of another patient.</summary>
		public bool IsGone { get; }

		internal ImageViewPair(long docNum,bool isOriginal,bool isGone) {
			DocNum=docNum;
			IsOriginal=isOriginal;
			IsGone=isGone;
		}
	}

	///<summary>An answer, made into rows off the window's thread. The rows are this answer's own: who changes one takes a copy.</summary>
	public sealed class ImageViewData {
		private readonly string _operationId;
		private readonly Dictionary<long,string> _dictETags=new Dictionary<long,string>();
		private readonly Dictionary<long,ImageViewPair> _dictPairs=new Dictionary<long,ImageViewPair>();
		private readonly Dictionary<long,PearlRequest> _dictAnalyses=new Dictionary<long,PearlRequest>();
		private readonly Dictionary<long,DbDocumentAdjust> _dictAdjusts=new Dictionary<long,DbDocumentAdjust>();
		private readonly HashSet<long> _hashSetNoteFiles=new HashSet<long>();
		public ImageViewQuestion Question { get; }
		///<summary>Null for a mount.</summary>
		public DbDocument? Document { get; }
		///<summary>Null for an image.</summary>
		public DbMount? Mount { get; }
		///<summary>The mount's slots in their order. Empty for an image.</summary>
		public IReadOnlyList<DbMountItem> ListMountItems { get; }=Array.Empty<DbMountItem>();
		public IReadOnlyList<DbMountItemGuide> ListGuides { get; }=Array.Empty<DbMountItemGuide>();
		///<summary>The image, or all that lie in the mount, by number: a slot can have more than one.</summary>
		public IReadOnlyList<DbDocument> ListDocuments { get; }
		///<summary>By number, the older first.</summary>
		public IReadOnlyList<DbImageDraw> ListImageDraws { get; }
		///<summary>Of an image in a mount: the mount, its description and the slot, from 1. Null for any other.</summary>
		public DocumentViewPlace? Place { get; }
		///<summary>The mount's version (If-Match), "" for an image.</summary>
		public string ETagMount { get; }="";

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public ImageViewData(ImageViewQuestion imageViewQuestion,JsonObject jsonObject) {
			Question=imageViewQuestion;
			_operationId=imageViewQuestion.MakeCall().Operation.OperationId;
			if(imageViewQuestion.DocNum>0) {
				Document=ReadDocument(jsonObject);
				ListDocuments=new[] { Document };
				if(jsonObject["Place"] is JsonObject jsonObjectPlace) {
					Place=System.Text.Json.JsonSerializer.Deserialize<DocumentViewPlace>(jsonObjectPlace,ApiJson.Options);
				}
			}
			else {
				Mount=ReadRow<DbMount>(FormTables.Get<DbMount>(),jsonObject["Mount"]);
				ETagMount=(string?)jsonObject["ETag"]??"";
				ListMountItems=ReadList(jsonObject["Items"],"Items").Select(x => ReadRow<DbMountItem>(FormTables.Get<DbMountItem>(),x)).ToList();
				ListGuides=ReadList(jsonObject["Guides"],"Guides").Select(ReadGuide).ToList();
				ListDocuments=ReadList(jsonObject["Documents"],"Documents").Select(x => ReadDocument(x)).OrderBy(x => x.DocNum).ToList();
			}
			if((Document?.DocNum??Mount!.MountNum)!=(imageViewQuestion.DocNum>0 ? imageViewQuestion.DocNum : imageViewQuestion.MountNum)) {
				throw Invalid("another image");
			}
			ListImageDraws=ReadList(jsonObject["Drawings"],"Drawings").Select(ReadDrawing).OrderBy(x => x.ImageDrawNum).ToList();
		}

		private ApiException Invalid(string field) {
			return ApiRowValues.MakeInvalidAnswer(_operationId,field);
		}

		private IEnumerable<JsonObject> ReadList(JsonNode? jsonNode,string field) {
			return ((jsonNode as JsonArray)??throw Invalid(field)).Select(x => (x as JsonObject)??throw Invalid(field));
		}

		private T ReadRow<T>(ApiRowTable apiRowTable,JsonNode? jsonNode) where T:TableBase {
			return (T)ApiRowValues.FromRead(apiRowTable,(jsonNode as JsonObject)??throw Invalid(typeof(T).Name),_operationId);
		}

		private DbDocument ReadDocument(JsonObject jsonObjectShown) {
			if(!(jsonObjectShown["Document"] is JsonObject jsonObject)) {
				throw Invalid("Document");
			}
			//What somebody wrote about it is not told to who opens it only to choose it, and a text that was read out of an image to nobody who looks at it.
			string[] arrayLeftOut=new[] { nameof(DbDocument.Note),nameof(DbDocument.Signature),nameof(DbDocument.OcrResponseData),nameof(DbDocument.SigIsTopaz) }.Where(x => !jsonObject.ContainsKey(x)).ToArray();
			foreach(string name in arrayLeftOut) {
				jsonObject[name]=name==nameof(DbDocument.SigIsTopaz) ? JsonValue.Create(false) : JsonValue.Create("");
			}
			DbDocument document=ReadRow<DbDocument>(FormTables.Get<DbDocument>(),jsonObject);
			document.SetColumnsNotKnown(arrayLeftOut);
			_dictETags[document.DocNum]=(string?)jsonObjectShown["ETag"]??"";
			if((bool?)jsonObjectShown["IsNoteFile"]==true) {
				_hashSetNoteFiles.Add(document.DocNum);
			}
			if(jsonObjectShown["Adjustments"] is JsonObject jsonObjectAdjust) {
				_dictAdjusts[document.DocNum]=ReadAdjust(document.DocNum,jsonObjectAdjust);
			}
			if(jsonObjectShown["Pair"] is JsonObject jsonObjectPair) {
				_dictPairs[document.DocNum]=new ImageViewPair((long?)jsonObjectPair["DocNum"]??0,(string?)jsonObjectPair["Is"]=="Original",(bool?)jsonObjectPair["IsGone"]??false);
			}
			if(jsonObjectShown["Analysis"] is JsonObject jsonObjectAnalysis) {
				if(!Enum.TryParse((string?)jsonObjectAnalysis["Status"],out EnumPearlStatus enumPearlStatus)) {
					throw Invalid("Analysis");
				}
				_dictAnalyses[document.DocNum]=new PearlRequest { DocNum=document.DocNum,RequestStatus=enumPearlStatus,DateTSent=ReadTime(jsonObjectAnalysis["DateTSent"]),
					DateTChecked=ReadTime(jsonObjectAnalysis["DateTChecked"]) };
			}
			return document;
		}

		private DateTime ReadTime(JsonNode? jsonNode) {
			if(jsonNode==null) {
				return DateTime.MinValue;
			}
			return DateTimeOffset.TryParse((string?)jsonNode,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeOffset) ? PracticeClock.FromApi(dateTimeOffset) : throw Invalid("a time");
		}

		private DbDocumentAdjust ReadAdjust(long docNum,JsonObject jsonObject) {
			if(!Enum.TryParse((string?)jsonObject["Smooth"]??nameof(ImageSmooth.Off),out ImageSmooth imageSmooth)) {
				throw Invalid("Smooth");
			}
			return new DbDocumentAdjust { DocumentAdjustNum=(long?)jsonObject["DocumentAdjustNum"]??0,DocNum=docNum,Gamma=(double?)jsonObject["Gamma"]??1,Sharpen=(int?)jsonObject["Sharpen"]??0,Smooth=imageSmooth,
				IsAutoContrast=(bool?)jsonObject["IsAutoContrast"]??false,IsInverted=(bool?)jsonObject["IsInverted"]??false,TrimStartMs=(int?)jsonObject["TrimStartMs"]??0,TrimEndMs=(int?)jsonObject["TrimEndMs"]??0 };
		}

		private DbMountItemGuide ReadGuide(JsonObject jsonObject) {
			if(!Enum.TryParse((string?)jsonObject["SlotKind"],out MountSlotKind mountSlotKind)) {
				throw Invalid("SlotKind");
			}
			return new DbMountItemGuide { MountItemGuideNum=(long?)jsonObject["MountItemGuideNum"]??0,MountItemNum=(long?)jsonObject["MountItemNum"]??throw Invalid("MountItemNum"),
				GuideLabel=(string?)jsonObject["GuideLabel"]??"",IsMirror=(bool?)jsonObject["IsMirror"]??false,SlotKind=mountSlotKind };
		}

		private DbImageDraw ReadDrawing(JsonObject jsonObject) {
			DbImageDraw imageDraw=ReadRow<DbImageDraw>(ApiRowTables.Get<DbImageDraw>(),jsonObject);
			imageDraw.Details="";
			if(!(jsonObject["Finding"] is JsonObject jsonObjectFinding)) {
				return imageDraw;
			}
			if(!Enum.TryParse((string?)jsonObjectFinding["Service"],out EnumImageAnnotVendor enumImageAnnotVendor)) {
				throw Invalid("Service");
			}
			int layer=(int?)jsonObjectFinding["Layer"]??throw Invalid("Layer");
			imageDraw.ImageAnnotVendor=enumImageAnnotVendor;
			imageDraw.Details=(string?)jsonObjectFinding["Details"]??"";
			if(enumImageAnnotVendor==EnumImageAnnotVendor.Pearl) {
				imageDraw.PearlLayer=(EnumCategoryOD)layer;
			}
			else {
				imageDraw.BetterDiagLayer=(EnumCategoryBetterDiag)layer;
			}
			return imageDraw;
		}

		///<summary>For each slot its image, null for an empty one: of more than one the first by number, as Documents.GetDocumentsForMountItems answers.</summary>
		public DbDocument?[] GetDocumentsOfItems(IReadOnlyList<DbMountItem> listMountItems) {
			return listMountItems.Select(x => ListDocuments.FirstOrDefault(y => y.MountItemNum==x.MountItemNum)).ToArray();
		}

		///<summary>Null when it is not in this answer.</summary>
		public DbDocument? GetDocument(long docNum) {
			return ListDocuments.FirstOrDefault(x => x.DocNum==docNum);
		}

		///<summary>The version of an image's record (If-Match), "" for one that is not in this answer.</summary>
		public string GetETag(long docNum) {
			return _dictETags.TryGetValue(docNum,out string? eTag) ? eTag : "";
		}

		///<summary>Null: no filter and no trim is stored.</summary>
		public DbDocumentAdjust? GetAdjust(long docNum) {
			return _dictAdjusts.TryGetValue(docNum,out DbDocumentAdjust? documentAdjust) ? documentAdjust.Copy() : null;
		}

		///<summary>Null: it is kept once.</summary>
		public ImageViewPair? GetPair(long docNum) {
			return _dictPairs.TryGetValue(docNum,out ImageViewPair? imageViewPair) ? imageViewPair : null;
		}

		///<summary>How far an analysis service is with the image, as the program's own row says it; null when it was not sent.</summary>
		public PearlRequest? GetAnalysis(long docNum) {
			return _dictAnalyses.TryGetValue(docNum,out PearlRequest? pearlRequest) ? pearlRequest : null;
		}

		///<summary>The file only holds a note that was once typed instead of a picture (Documents.IsDocumentNoteOnly).</summary>
		public bool IsNoteFile(long docNum) {
			return _hashSetNoteFiles.Contains(docNum);
		}

		///<summary>The guide of a slot, null when it has none.</summary>
		public DbMountItemGuide? GetGuide(long mountItemNum) {
			return ListGuides.FirstOrDefault(x => x.MountItemNum==mountItemNum);
		}
	}

	///<summary>For a caller that waits for one answer.</summary>
	public static class ImageViewReads {
		///<summary>With ImageAccess.Current. Null when the image or the mount is gone. Throws ApiException.</summary>
		public static ImageViewData? Get(long docNum,long mountNum,long patNum,bool isBackground=false) {
			ImageViewQuestion imageViewQuestion=new ImageViewQuestion(docNum,mountNum,patNum,ImageAccess.Current);
			ApiCall apiCall=imageViewQuestion.MakeCall();
			apiCall.IsBackground=isBackground;
			try {
				return new ImageViewData(imageViewQuestion,SetupLists.SetupListCalls.Send<JsonObject>(apiCall).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}
	}
}
