// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.4, 3.5 and 4.3): mounts through the OpenPMS API, and images that go into one, move in it, come out of it, or go to
// another patient: one save for each gesture, with the images as the user saw them, so that all of it is done or none. An analysis service's findings go along by themselves.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>Each throws ApiException, with nothing changed, unless the answer was lost.</summary>
	public static class MountSaves {
		public const string What="mount";
		private const string _pathName="MountNum";
		///<summary>How long the key of a new mount whose save got no answer is used again: for who presses again at once, not for a second mount of the same layout later.</summary>
		private static readonly TimeSpan _spanMountKeyKept=TimeSpan.FromMinutes(2);
		private static readonly object _lock=new object();
		///<summary>New mounts whose save got no answer, by patient, layout and category.</summary>
		private static readonly Dictionary<string,(Guid mountKey,DateTimeOffset dateTimeKept)> _dictMountKeysKept=new Dictionary<string,(Guid,DateTimeOffset)>(StringComparer.Ordinal);

		#region An image as the user saw it
		///<summary>What a gesture sends of an image: its number and the state the user saw. Refused before anything is sent when somebody changed or deleted it since.</summary>
		private static JsonObject See(Document documentSeen) {
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(DocumentSaves.What,
				() => ImagesCalls.ReadWhole(ApiOperations.GetDocument,nameof(Document.DocNum),documentSeen.DocNum));
			if(!MountRegroup.IsUnchanged(DocumentSaves.ToDocument(answer,ApiOperations.GetDocument),documentSeen)) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.PlaceMountImage,DocumentSaves.What);
			}
			return new JsonObject { [nameof(Document.DocNum)]=documentSeen.DocNum,["ETag"]=eTag };
		}

		private static JsonNode? SeeOrNull(Document? documentSeen) {
			return documentSeen==null ? null : See(documentSeen);
		}

		private static JsonArray SeeAll(IEnumerable<Document> enumerableSeen) {
			return new JsonArray(enumerableSeen.Select(x => (JsonNode?)See(x)).ToArray());
		}

		///<summary>Sends the gesture. When findings move and the API cannot read an image's size from its file, the sizes go along and it is sent again; nothing was done before.
		///funcPartners: with a move, the images that go along because they are the other of a pair, named only then.</summary>
		private static JsonObject Send(ApiOperation apiOperation,JsonObject body,long mountNum,IReadOnlyList<Document> listDocuments,Func<Document,Size>? funcSizeBitmap,
			Func<List<Document>>? funcPartners=null)
		{
			try {
				return SendGesture(apiOperation,body,mountNum,listDocuments,funcSizeBitmap,funcPartners);
			}
			catch(ApiException ex) when(ex.Status==404 && mountNum!=0) {//the images were there just now: the mount is gone, or its slot
				if(ImagesCalls.IsGone(ApiOperations.GetMountWhole,_pathName,mountNum)) {
					throw new ApiDeletedElsewhereException(ex,What);
				}
				throw SetupListCalls.MakeChangedElsewhere(apiOperation,What);
			}
		}

		private static JsonObject SendGesture(ApiOperation apiOperation,JsonObject body,long mountNum,IReadOnlyList<Document> listDocuments,Func<Document,Size>? funcSizeBitmap,
			Func<List<Document>>? funcPartners)
		{
			Dictionary<string,long>? path=mountNum==0 ? null : ImagesCalls.Path(_pathName,mountNum);
			try {
				return ImagesCalls.Save<JsonObject>(new object(),apiOperation,body,path,what:What).Value!;
			}
			catch(ApiException ex) when(ex.Code=="image_size_required" && funcSizeBitmap!=null) {
				body=body.DeepClone().AsObject();//the first request keeps its own body
				List<Document> listPartners=funcPartners?.Invoke()??new List<Document>();
				if(listPartners.Count>0) {
					body["Partners"]=SeeAll(listPartners);
				}
				foreach(JsonObject seen in GetSeen(body)) {
					Document? document=listDocuments.Concat(listPartners).FirstOrDefault(x => x.DocNum==(long)seen[nameof(Document.DocNum)]!);
					Size size=document==null ? Size.Empty : funcSizeBitmap(document);
					if(!size.IsEmpty) {
						seen["PixelWidth"]=size.Width;
						seen["PixelHeight"]=size.Height;
					}
				}
				return ImagesCalls.Save<JsonObject>(new object(),apiOperation,body,path,what:What).Value!;
			}
		}

		private static IEnumerable<JsonObject> GetSeen(JsonNode? jsonNode) {
			if(jsonNode is JsonObject jsonObject) {
				return jsonObject.ContainsKey("ETag") && jsonObject.ContainsKey(nameof(Document.DocNum)) ? new[] { jsonObject } : jsonObject.SelectMany(x => GetSeen(x.Value)).ToArray();
			}
			return jsonNode is JsonArray jsonArray ? jsonArray.SelectMany(GetSeen).ToArray() : Array.Empty<JsonObject>();
		}

		///<summary>The images that were changed, put into the objects the window shows.</summary>
		private static void Take(JsonObject answer,ApiOperation apiOperation,params Document?[] arrayShown) {
			if(!(answer["Documents"] is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Documents");
			}
			foreach(Document documentStored in jsonArray.Select(x => DocumentSaves.ToDocument(x as JsonObject,apiOperation))) {
				Document? documentShown=arrayShown.FirstOrDefault(x => x!=null && x.DocNum==documentStored.DocNum);
				if(documentShown!=null) {
					DocumentSaves.PutBack(documentShown,documentStored);
				}
			}
		}
		#endregion An image as the user saw it

		#region Within a mount
		///<summary>Into another slot; the image there, if any, takes the first one's. crop: the crop to have in an empty slot (its middle, as a document keeps it), null for none.
		///</summary>
		public static void MoveToSlot(long mountNum,Document document,MountItem mountItemTo,Document? documentInSlot,Rectangle? crop,Func<Document,Size> funcSizeBitmap) {
			Place("MoveToSlot",mountNum,document,mountItemTo,documentInSlot,crop,funcSizeBitmap);
		}

		///<summary>Out of its slot, into the unmounted area.</summary>
		public static void Unmount(long mountNum,Document document,Func<Document,Size> funcSizeBitmap) {
			Place("Unmount",mountNum,document,null,null,null,funcSizeBitmap);
		}

		///<summary>An unmounted image into a slot, whose image, if any, is unmounted.</summary>
		public static void Remount(long mountNum,Document document,MountItem mountItemSlot,Document? documentInSlot,Func<Document,Size> funcSizeBitmap) {
			Place("Remount",mountNum,document,mountItemSlot,documentInSlot,null,funcSizeBitmap);
		}

		private static void Place(string gesture,long mountNum,Document document,MountItem? mountItemTo,Document? documentInSlot,Rectangle? crop,Func<Document,Size> funcSizeBitmap) {
			JsonObject body=new JsonObject { ["Gesture"]=gesture,["Document"]=See(document) };
			if(mountItemTo!=null) {
				body[nameof(MountItem.MountItemNum)]=mountItemTo.MountItemNum;
				body["InSlot"]=SeeOrNull(documentInSlot);
			}
			if(crop!=null) {
				body["Crop"]=new JsonObject { ["CropX"]=crop.Value.X,["CropY"]=crop.Value.Y,["CropW"]=crop.Value.Width,["CropH"]=crop.Value.Height };
			}
			List<Document> listDocuments=new[] { document,documentInSlot }.Where(x => x!=null).Select(x => x!).ToList();
			Take(Send(ApiOperations.PlaceMountImage,body,mountNum,listDocuments,funcSizeBitmap),ApiOperations.PlaceMountImage,document,documentInSlot);
		}

		///<summary>See CaptureSaves.Retake. isCheckOnly: only whether it may be done, before the capture starts; nothing is changed, and null returned.</summary>
		public static MountItem? Retake(Document document,long mountNum,string session,Guid sessionKey,bool isCheckOnly) {
			JsonObject body=new JsonObject { ["Document"]=See(document),["Session"]=session };
			if(sessionKey!=Guid.Empty) {
				body["SessionKey"]=sessionKey.ToString("D");
			}
			if(isCheckOnly) {
				body["CheckOnly"]=true;
			}
			JsonObject answer=Send(ApiOperations.RetakeMountImage,body,mountNum,new[] { document },x => ImageStore.GetImageSize(x));
			if(isCheckOnly) {
				return null;
			}
			Take(answer,ApiOperations.RetakeMountImage,document);
			return ImagesCalls.ToRows<MountItem>(answer["Items"],ApiOperations.RetakeMountImage,"Items").Find(x => x.MountItemNum==document.MountItemNum)
				??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.RetakeMountImage.OperationId,"Items");
		}
		#endregion Within a mount

		#region Into and out of a mount
		public static void TakeOut(long mountNum,Document document,Func<Document,Size> funcSizeBitmap) {
			Take(Send(ApiOperations.TakeImageOutOfMount,new JsonObject { ["Document"]=See(document) },mountNum,new[] { document },funcSizeBitmap),
				ApiOperations.TakeImageOutOfMount,document);
		}

		///<summary>keptFor: "Note" or "Drawings" when the empty mount was kept for them, else "".</summary>
		public static List<long> Split(long mountNum,List<Document> listDocuments,Func<Document,Size> funcSizeBitmap,out bool isMountDeleted,out string keptFor) {
			JsonObject answer=Send(ApiOperations.SplitMount,new JsonObject { ["Documents"]=SeeAll(listDocuments) },mountNum,listDocuments,funcSizeBitmap);
			isMountDeleted=(bool)answer["MountDeleted"]!;
			keptFor=(string?)answer["KeptFor"]??"";
			return answer["DocNums"]!.AsArray().Select(x => (long)x!).ToList();
		}

		///<summary>mountItemNumSlot 0: the unmounted area. Returns the mount item the image went into.</summary>
		public static long Drop(long mountNum,Document document,long mountItemNumSlot,Document? documentInSlot,Func<Document,Size> funcSizeBitmap) {
			JsonObject body=new JsonObject { ["Document"]=See(document),[nameof(MountItem.MountItemNum)]=SetupListCalls.ToKey(mountItemNumSlot),["InSlot"]=SeeOrNull(documentInSlot) };
			List<Document> listDocuments=new[] { document,documentInSlot }.Where(x => x!=null).Select(x => x!).ToList();
			Document documentStored=document.Copy();
			Take(Send(ApiOperations.DropImageIntoMount,body,mountNum,listDocuments,funcSizeBitmap),ApiOperations.DropImageIntoMount,documentStored);
			return documentStored.MountItemNum;
		}

		///<summary>Returns the new mount's number.</summary>
		public static long Group(MountRegroup.GroupRequest groupRequest) {
			List<Document> listDocuments=groupRequest.ListDocumentsBySlot.Where(x => x!=null).Select(x => x!).Concat(groupRequest.ListDocumentsOverflow).ToList();
			JsonObject body=new JsonObject { [nameof(Document.PatNum)]=groupRequest.PatNum,[nameof(Document.DocCategory)]=groupRequest.DocCategory,
				[nameof(Document.DateCreated)]=ToText(groupRequest.DateCreated),["Slots"]=new JsonArray(groupRequest.ListDocumentsBySlot.Select(SeeOrNull).ToArray()),
				["Unmounted"]=SeeAll(groupRequest.ListDocumentsOverflow) };
			if(!string.IsNullOrWhiteSpace(groupRequest.Description)) {
				body[nameof(Document.Description)]=groupRequest.Description;
			}
			if(groupRequest.MountDef!=null) {
				body["MountDefNum"]=groupRequest.MountDef.MountDefNum;
			}
			else {//the slots of a grid have the size of the largest image
				body["GridColumns"]=groupRequest.GridColumns;
				foreach(JsonObject seen in GetSeen(body)) {
					Size size=groupRequest.FuncSizeBitmap(listDocuments.First(x => x.DocNum==(long)seen[nameof(Document.DocNum)]!));
					seen["PixelWidth"]=Math.Max(1,size.Width);
					seen["PixelHeight"]=Math.Max(1,size.Height);
				}
			}
			return ImagesCalls.ToRow<Mount>(Send(ApiOperations.GroupImagesIntoMount,body,0,listDocuments,groupRequest.FuncSizeBitmap),ApiOperations.GroupImagesIntoMount,"the mount")
				.MountNum;
		}
		#endregion Into and out of a mount

		#region A mount itself
		///<summary>A patient's mount of a layout, with its slots, their camera guides and its scale. When no answer came, the same mount asked for again soon after is the one that was
		///made then, if any was.</summary>
		public static Mount CreateFromDef(long mountDefNum,long patNum,long docCategory,TimeProvider? timeProvider=null) {
			string kept=patNum+" "+mountDefNum+" "+docCategory;
			DateTimeOffset dateTimeNow=(timeProvider??TimeProvider.System).GetUtcNow();
			bool isKept;
			(Guid mountKey,DateTimeOffset dateTimeKept) keyKept;
			lock(_lock) {
				isKept=_dictMountKeysKept.Remove(kept,out keyKept) && dateTimeNow-keyKept.dateTimeKept<_spanMountKeyKept;
			}
			Guid mountKey=isKept ? keyKept.mountKey : Guid.NewGuid();
			try {
				try {
					return SendFromDef(mountDefNum,patNum,docCategory,mountKey);
				}
				//The mount of that time was deleted since, or the key is another mount's: this is a new one.
				catch(ApiException ex) when(isKept && (ex.Status==404 || ex.Code=="mount_key_used")) {
					ApiLog.Write("MA-ROUTE-IMAGES: a new mount gets a key of its own: "+ex.ToLogLine());
					mountKey=Guid.NewGuid();
					return SendFromDef(mountDefNum,patNum,docCategory,mountKey);
				}
			}
			catch(ApiException ex) when(ImagesCalls.IsWithoutAnswer(ex)) {
				lock(_lock) {
					_dictMountKeysKept[kept]=(mountKey,dateTimeNow);
				}
				throw;
			}
		}

		private static Mount SendFromDef(long mountDefNum,long patNum,long docCategory,Guid mountKey) {
			JsonObject body=new JsonObject { [nameof(Mount.PatNum)]=patNum,["MountDefNum"]=mountDefNum,[nameof(Mount.DocCategory)]=docCategory,["MountKey"]=mountKey.ToString("D") };
			return ImagesCalls.ToRow<Mount>(ImagesCalls.Save<JsonObject>(new object(),ApiOperations.CreateMountFromDef,body,what:What).Value,ApiOperations.CreateMountFromDef,"the mount");
		}

		///<summary>Saves what differs between the two, with the images' category and the lines in the security log. isDragged: to another category, in the list. False when nothing
		///does. Refused when somebody changed the same or deleted the mount meanwhile.</summary>
		public static bool SaveInfo(Mount mount,Mount mountOld,bool isDragged=false) {
			return ImagesCalls.WhileThere(What,() => SaveChange(mount,mountOld,isDragged));
		}

		private static bool SaveChange(Mount mount,Mount mountOld,bool isDragged) {
			JsonObject body=ImagesCalls.ToChanges(mount,mountOld);
			if(body.Count==0) {
				return false;
			}
			(JsonObject answer,string eTag)=ImagesCalls.ReadWhole(ApiOperations.GetMountWhole,_pathName,mount.MountNum);
			JsonObject changesElsewhere=ImagesCalls.ToChanges(ImagesCalls.ToRow<Mount>(answer,ApiOperations.GetMountWhole,"the mount"),mountOld);
			if(body.Any(x => changesElsewhere.ContainsKey(x.Key))) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.UpdateMount,What);
			}
			body["Reason"]=isDragged ? "Category" : "MountInfo";
			ImagesCalls.Save<JsonObject>(new object(),ApiOperations.UpdateMount,body,ImagesCalls.Path(_pathName,mount.MountNum),eTag,What);
			return true;
		}

		///<summary>Deletes the mount with the images in it as the user sees it, and the other images of their pairs. One that is gone already is no error. funcGetSheetDates: the
		///dates of the sheets that show an image, or with null the mount, asked for only when that is why it is refused; null reads them from the database.</summary>
		public static void Delete(long mountNum,IEnumerable<Document> enumerableDocuments,Func<Document?,List<DateTime>>? funcGetSheetDates=null) {
			List<Document> listDocuments=enumerableDocuments.ToList();
			try {
				string eTag=ImagesCalls.ReadWhole(ApiOperations.GetMountWhole,_pathName,mountNum).eTag;
				string docNums=string.Join(",",listDocuments.Select(x => x.DocNum.ToString(CultureInfo.InvariantCulture)));
				ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteMount,null,ImagesCalls.Path(_pathName,mountNum),eTag,What,
					query:docNums=="" ? null : new[] { new KeyValuePair<string,string>("WithImages",docNums) });
			}
			catch(ApiException ex) when(ex.Status==404) {
				ApiLog.Write("MA-ROUTE-IMAGES: mount "+mountNum.ToString(CultureInfo.InvariantCulture)+" was gone already: "+ex.ToLogLine());
			}
			catch(ApiException ex) when(ImagesCalls.IsOnASheet(ex)) {
				ApiException? apiException=DocumentSaves.MakeOnASheet(ex,listDocuments,funcGetSheetDates);
				if(apiException!=null) {
					throw apiException;
				}
				List<DateTime> listDates=funcGetSheetDates?.Invoke(null)??Sheets.GetForMount(mountNum).Select(x => x.DateTimeSheet).ToList();
				throw listDates.Count==0 ? ex
					: ImagesCalls.MakeOnASheet(ex,Lans.g("ControlImageDisplay","Cannot delete mount, it is referenced by sheets with the following dates"),listDates);
			}
		}

		///<summary>Takes back a mount that was made for a capture and got no image. reason: SessionRefused, SessionEmpty or CameraSessionEmpty. False when it has an image after
		///all, and stays. One that is gone already is taken back.</summary>
		public static bool Discard(long mountNum,string reason,string text="") {
			JsonObject body=new JsonObject { ["Reason"]=reason };
			if(text!="") {
				body["Text"]=CaptureSaves.Cut(text,CaptureSaves.LengthTextMax);//a longer one would be refused, and the empty mount would stay
			}
			try {
				ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.DiscardMount,body,ImagesCalls.Path(_pathName,mountNum),what:What);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="mount_has_images") {
				return false;
			}
			catch(ApiException ex) when(ex.Status==404) {
				ApiLog.Write("MA-ROUTE-IMAGES: mount "+mountNum.ToString(CultureInfo.InvariantCulture)+" was gone already: "+ex.ToLogLine());
			}
			return true;
		}
		#endregion A mount itself

		#region To another patient, copies
		///<summary>Moves single images, or a mount with the images in it, to another patient. Returns every image that moved; filesLeft: old files that the API removes later.
		///</summary>
		public static List<long> Move(List<Document> listDocuments,Mount? mount,long patNumTo,Func<Document,Size> funcSizeBitmap,out int filesLeft) {
			JsonObject body=new JsonObject { [nameof(Document.PatNum)]=patNumTo };
			if(mount==null) {
				body["Documents"]=SeeAll(listDocuments);
			}
			else {
				string eTagMount=ImagesCalls.WhileThere(What,() => ImagesCalls.ReadWhole(ApiOperations.GetMountWhole,_pathName,mount.MountNum)).eTag;
				body["Mount"]=new JsonObject { [nameof(Mount.MountNum)]=mount.MountNum,["ETag"]=eTagMount,["Documents"]=SeeAll(listDocuments) };
			}
			JsonObject answer=Send(ApiOperations.MoveImagesToPatient,body,0,listDocuments,funcSizeBitmap,
				() => DocumentPairs.GetPartners(listDocuments).Where(x => x.MountItemNum!=0).ToList());//one that leaves a mount
			filesLeft=(int)answer["FilesLeft"]!;
			return answer["DocNums"]!.AsArray().Select(x => (long)x!).ToList();
		}

		///<summary>Copies one image, or with mountNum a mount with its images. Returns the numbers of the copies; mountNumCopy: the mount's. countWithoutFindings: copies that do not
		///show an analysis service's findings, because the image's size could not be read.</summary>
		public static List<long> Copy(long docNum,long mountNum,long patNumTo,long docCategory,long mountItemNumTo,bool isWithDrawings,Size size,out long mountNumCopy,
			out int countWithoutFindings)
		{
			JsonObject body=new JsonObject { [nameof(Document.PatNum)]=patNumTo,[nameof(Document.DocCategory)]=docCategory,["WithDrawings"]=isWithDrawings };
			body[mountNum!=0 ? nameof(Mount.MountNum) : nameof(Document.DocNum)]=mountNum!=0 ? mountNum : docNum;
			if(mountItemNumTo!=0) {
				body[nameof(MountItem.MountItemNum)]=mountItemNumTo;
			}
			if(!size.IsEmpty) {
				body["PixelWidth"]=size.Width;
				body["PixelHeight"]=size.Height;
			}
			JsonObject answer;
			try {
				answer=ImagesCalls.Save<JsonObject>(new object(),ApiOperations.CopyImages,body,what:What).Value!;
			}
			catch(ApiException ex) when(ex.Status==404 && (mountNum!=0 ? ImagesCalls.IsGone(ApiOperations.GetMountWhole,_pathName,mountNum)
				: ImagesCalls.IsGone(ApiOperations.GetDocument,nameof(Document.DocNum),docNum)))
			{
				throw new ApiDeletedElsewhereException(ex,mountNum!=0 ? What : DocumentSaves.What);
			}
			mountNumCopy=(long?)answer[nameof(Mount.MountNum)]??0;
			countWithoutFindings=(answer["DocNumsWithoutFindings"] as JsonArray)?.Count??0;
			return answer["DocNums"]!.AsArray().Select(x => (long)x!).ToList();
		}
		#endregion To another patient, copies

		private static string? ToText(DateTime dateTime) {
			return PracticeClock.ToApiText(dateTime);
		}
	}

	///<summary>The slots of a mount while its layout is edited: MountItems reads and writes them here, and they are saved together. Dispose without Save leaves the mount as it was.
	///</summary>
	public sealed class MountLayoutDraft:IDisposable {
		///<summary>The one open now; the layout window is modal.</summary>
		public static MountLayoutDraft? Current { get; private set; }
		private readonly MountLayoutDraft? _mountLayoutDraftBefore=Current;
		private readonly List<MountItem> _listMountItems;
		///<summary>Where each slot is stored.</summary>
		private readonly Dictionary<long,(int xpos,int ypos)> _dictPlacesStored;
		private readonly string _eTag;
		private readonly Mount _mount;
		private long _numTemporary;
		public long MountNum { get; }

		///<summary>Throws ApiException when the mount cannot be read.</summary>
		public MountLayoutDraft(long mountNum) {
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(MountSaves.What,() => ImagesCalls.ReadWhole(ApiOperations.GetMountWhole,nameof(Mount.MountNum),mountNum));
			MountNum=mountNum;
			_eTag=eTag;
			_mount=ImagesCalls.ToRow<Mount>(answer,ApiOperations.GetMountWhole,"the mount");
			_listMountItems=ImagesCalls.ToRows<MountItem>(answer["Items"],ApiOperations.GetMountWhole,"Items");
			_dictPlacesStored=_listMountItems.ToDictionary(x => x.MountItemNum,x => (x.Xpos,x.Ypos));
			Current=this;
		}

		public void Dispose() {
			Current=_mountLayoutDraftBefore;
		}

		///<summary>As the database gives them: copies, in order.</summary>
		public List<MountItem> GetItems() {
			return _listMountItems.OrderBy(x => x.ItemOrder).Select(x => x.Copy()).ToList();
		}

		///<summary>The slot is kept as the database gives it back. A text that was not given is empty: the layout window takes any other for a text item, and puts it before the slots. And it
		///is not new any more: the slot's own window would add it once more.</summary>
		public long Insert(MountItem mountItem) {
			mountItem.TextShowing??="";
			mountItem.ToothNumbers??="";
			mountItem.MountItemNum=--_numTemporary;
			MountItem mountItemKept=mountItem.Copy();
			mountItemKept.IsNew=false;
			_listMountItems.Add(mountItemKept);
			return mountItem.MountItemNum;
		}

		public void Update(MountItem mountItem) {
			int idx=_listMountItems.FindIndex(x => x.MountItemNum==mountItem.MountItemNum);
			if(idx>=0) {
				_listMountItems[idx]=mountItem.Copy();
			}
		}

		public void Delete(MountItem mountItem) {
			_listMountItems.RemoveAll(x => x.MountItemNum==mountItem.MountItemNum);
		}

		///<summary>One slot or text of a mount, changed outside its layout window. Refused when somebody changed the same slot since mountItemOld was read.</summary>
		public static void SaveItem(MountItem mountItem,MountItem mountItemOld) {
			using MountLayoutDraft mountLayoutDraft=new MountLayoutDraft(mountItem.MountNum);
			MountItem? mountItemStored=mountLayoutDraft.GetItems().Find(x => x.MountItemNum==mountItem.MountItemNum);
			if(mountItemStored==null || ImagesCalls.ToChanges(mountItemStored,mountItemOld).Count>0) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveMount,MountSaves.What);
			}
			mountLayoutDraft.Update(mountItem);
			mountLayoutDraft.Save(mountLayoutDraft._mount.Width,mountLayoutDraft._mount.Height);
		}

		///<summary>Saves the slots, and the mount's size. Those of unmounted images are neither sent nor changed. Throws ApiException, with nothing changed: the draft stays. So
		///for a slot that was left above the mount, where the window adds it: its text names the slot.</summary>
		public void Save(int width,int height) {
			JsonArray jsonArray=new JsonArray();
			int itemOrder=0;
			foreach(MountItem mountItem in GetItems().Where(x => x.ItemOrder!=-1)) {
				mountItem.ItemOrder=string.IsNullOrEmpty(mountItem.TextShowing) ? ++itemOrder : 0;//without gaps, as the layout window numbers them when it opens
				if(MountSlotPlaces.IsPutOutside(mountItem.Xpos,mountItem.Ypos,
					_dictPlacesStored.TryGetValue(mountItem.MountItemNum,out (int,int) placeStored) ? placeStored : ((int,int)?)null))
				{
					throw ImagesCalls.MakeRefused(ApiOperations.SaveMount,422,MountSlotPlaces.CodeOutside,MountSlotPlaces.GetTextOutside(mountItem.ItemOrder,mountItem.TextShowing));
				}
				JsonObject item=ImagesCalls.ToCreate(mountItem);
				if(mountItem.MountItemNum>0) {
					item[nameof(MountItem.MountItemNum)]=mountItem.MountItemNum;
				}
				jsonArray.Add((JsonNode)item);
			}
			JsonObject body=new JsonObject { [nameof(Mount.MountNum)]=MountNum,[nameof(Mount.Width)]=width,[nameof(Mount.Height)]=height,["Items"]=jsonArray };
			ImagesCalls.WhileThere(MountSaves.What,() => ImagesCalls.Save<JsonObject>(this,ApiOperations.SaveMount,body,eTag:_eTag,what:MountSaves.What));
		}
	}
}
