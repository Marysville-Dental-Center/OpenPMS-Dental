// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.1 to 3.4, 4.1 and 4.3): the files and documents of a patient's images through the OpenPMS API: a new file with its record
// and all its fields in one save, each gesture that changes a record, delete, what is worked out from the pixels, and files that others put into the folder.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What the user did to a document: updateDocument's Reason, by name. The security log's line follows from it.</summary>
	public enum DocumentGesture {
		ItemInfo,
		Flip,
		RotateLeft,
		RotateRight,
		Rotate180,
		Crop,
		Size,
		Adjust,
		Teeth,
		Category,
	}

	public static class DocumentSaves {
		public const string What="image";
		private const string _pathName="DocNum";
		///<summary>As the API takes it: none, or a dot and up to 20 characters that the name of a file can hold on Windows, without another dot or a blank at the end.</summary>
		private static readonly Regex _regexExtension=new Regex(@"^\z|^\.[^\x00-\x1F./\\:*?""<>|]{0,19}[^\x00-\x20./\\:*?""<>|]\z",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
		///<summary>What the number of the new document takes the place of in a description, with isDocNumFilled.</summary>
		public const string DocNumPlace="{DocNum}";
		private static readonly string[] _arrayColumnsCrop={ nameof(Document.CropX),nameof(Document.CropY),nameof(Document.CropW),nameof(Document.CropH) };
		private static readonly string[] _arrayColumnsTurn={ nameof(Document.IsFlipped),nameof(Document.DegreesRotated),nameof(Document.CropW),nameof(Document.CropH) };
		private static readonly object _lock=new object();
		///<summary>New files whose save got no answer, by what they are: the same file for the same place, saved again, has the same key, so that nothing is there twice.</summary>
		private static readonly Dictionary<string,Guid> _dictFileKeysKept=new Dictionary<string,Guid>(StringComparer.Ordinal);

		#region New
		///<summary>Files a document that is not stored yet, whose FileName is its extension: first the file, which shows nowhere, then the record with every field. Returns it as
		///it is stored. Throws ApiException, with nothing in the chart, unless the answer was lost; the same file imported again is then found, not doubled. taskNum: with
		///TaskAttachment, the stored task, which has this patient; 0 for none.</summary>
		public static Document Create(Document document,ImageFile imageFile,bool isDocNumFilled=false,DocumentOrigin documentOrigin=DocumentOrigin.None,long taskNum=0) {
			if(document.DocNum!=0) {
				throw new InvalidOperationException("The document is stored already.");
			}
			string extension=document.FileName;
			if(!_regexExtension.IsMatch(extension)) {
				throw ImagesCalls.MakeRefused(ApiOperations.UploadDocumentFile,422,"extension",Lans.g("DocumentSaves","A file with this ending cannot be saved:")+" "+extension);
			}
			JsonObject record=ImagesCalls.ToCreate(document);
			record.Remove(nameof(Document.FileName));
			if(document.MountItemNum!=0) {
				record.Remove(nameof(Document.ToothNumbers));//the API gives it those of its slot; its rotation is its own, as sent
			}
			if(isDocNumFilled) {//DocNumPlace in the description becomes the document's number
				record["FillDocNum"]=true;
			}
			PutOrigin(record,documentOrigin,taskNum);
			string kept=imageFile.Sha256+" "+record.ToJsonString();
			Guid fileKey;
			lock(_lock) {
				if(!_dictFileKeysKept.TryGetValue(kept,out fileKey)) {
					fileKey=Guid.NewGuid();
					_dictFileKeysKept[kept]=fileKey;
				}
			}
			bool isStored=false;
			try {
				JsonObject recordFile=new JsonObject { [nameof(Document.PatNum)]=document.PatNum,["Extension"]=extension };
				PutOrigin(recordFile,documentOrigin,taskNum);
				DocumentFileStored documentFileStored=ImagesCalls.SendFile<DocumentFileStored>(ApiOperations.UploadDocumentFile,"Document",recordFile,imageFile,fileKey).Value!;
				isStored=true;
				record[nameof(Document.FileName)]=documentFileStored.FileName;
				record["Sha256"]=imageFile.Sha256;
				JsonObject answer=ImagesCalls.Save<JsonObject>(new object(),ApiOperations.CreateDocument,record,what:What).Value!;
				Forget(kept);
				return ToDocument(answer,ApiOperations.CreateDocument);
			}
			catch(ApiException ex) when(!ImagesCalls.IsWithoutAnswer(ex)) {
				Forget(kept);
				if(isStored) {
					DiscardFile(fileKey);
				}
				if(documentOrigin==DocumentOrigin.None && ex is ApiForbiddenException apiForbiddenException && ImagesCalls.IsUnnamed(apiForbiddenException)) {
					throw ImagesCalls.MakeNotGranted(apiForbiddenException,EnumPermType.ImageCreate);
				}
				throw;
			}
		}

		private static void PutOrigin(JsonObject record,DocumentOrigin documentOrigin,long taskNum) {
			if(documentOrigin!=DocumentOrigin.None) {
				record["Origin"]=documentOrigin.ToString();
			}
			if(documentOrigin==DocumentOrigin.TaskAttachment && taskNum!=0) {
				record["TaskNum"]=taskNum;
			}
		}

		private static void Forget(string kept) {
			lock(_lock) {
				_dictFileKeysKept.Remove(kept);
			}
		}

		///<summary>Takes back a file that no document came of: left there, the API would file it in the first category after a day.</summary>
		public static void DiscardFile(Guid fileKey) {
			try {
				ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.DiscardDocumentFile,new JsonObject { ["FileKey"]=fileKey.ToString("D") });
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-IMAGES: a file that was refused could not be taken back: "+ex.ToLogLine());
			}
		}
		#endregion New

		#region Changes
		///<summary>Saves what the gesture changed of a document, documentOld being the copy from before it. Returns false when it changed nothing. Refused, with nothing saved, when
		///somebody changed the same or deleted the image meanwhile. isSlotTeethToo: with Teeth, the slot of the mount gets them too. funcGetSize: the image's own size, asked for only when an
		///analysis service's findings must move with it and the API cannot read it from the file.</summary>
		public static bool Change(Document document,Document documentOld,DocumentGesture documentGesture,bool isSlotTeethToo=false,Func<Size>? funcGetSize=null) {
			return ImagesCalls.WhileThere(What,() => SaveChange(document,documentOld,documentGesture,isSlotTeethToo,funcGetSize));
		}

		private static bool SaveChange(Document document,Document documentOld,DocumentGesture documentGesture,bool isSlotTeethToo,Func<Size>? funcGetSize) {
			JsonObject body=ImagesCalls.ToChanges(document,documentOld);
			string? columnOther=body.Select(x => x.Key).FirstOrDefault(x => !GetColumns(documentGesture).Contains(x));
			if(columnOther!=null) {
				throw new InvalidOperationException("Document."+columnOther+" is not saved with "+documentGesture+".");
			}
			if(body.Count==0 && !isSlotTeethToo) {
				return false;
			}
			(JsonObject answer,string eTag)=ImagesCalls.ReadWhole(ApiOperations.GetDocument,_pathName,document.DocNum);
			Document documentStored=ToDocument(answer,ApiOperations.GetDocument);
			JsonObject changesStored=ImagesCalls.ToChanges(document,documentStored);
			if(body.All(x => !changesStored.ContainsKey(x.Key)) && !isSlotTeethToo) {
				return true;//saved already: this save was sent before, and its answer was lost
			}
			JsonObject changesElsewhere=ImagesCalls.ToChanges(documentStored,documentOld);
			if(body.Any(x => changesElsewhere.ContainsKey(x.Key) && changesStored.ContainsKey(x.Key))) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.UpdateDocument,What);
			}
			body["Reason"]=documentGesture.ToString();
			if(isSlotTeethToo) {
				body["SlotTeethToo"]=true;
			}
			JsonObject answerSaved=SaveAskingSize(document.DocNum,funcGetSize,() => ImagesCalls.Save<JsonObject>(new object(),ApiOperations.UpdateDocument,body,
				ImagesCalls.Path(_pathName,document.DocNum),eTag,What)).Value!;
			document.DateTStamp=ToDocument(answerSaved,ApiOperations.UpdateDocument).DateTStamp;
			return true;
		}

		private static string[] GetColumns(DocumentGesture documentGesture) {
			switch(documentGesture) {
				case DocumentGesture.ItemInfo:
					return new[] { nameof(Document.Description),nameof(Document.DocCategory),nameof(Document.ImgType),nameof(Document.DateCreated),nameof(Document.ToothNumbers),
						nameof(Document.ProvNum),nameof(Document.PrintHeading) };
				case DocumentGesture.Flip:
				case DocumentGesture.RotateLeft:
				case DocumentGesture.RotateRight:
				case DocumentGesture.Rotate180:
					return _arrayColumnsTurn;
				case DocumentGesture.Crop:
				case DocumentGesture.Adjust:
					return _arrayColumnsCrop;
				case DocumentGesture.Size:
					return _arrayColumnsCrop.Concat(_arrayColumnsTurn).ToArray();
				case DocumentGesture.Teeth:
					return new[] { nameof(Document.ToothNumbers) };
				case DocumentGesture.Category:
					return new[] { nameof(Document.DocCategory) };
				default:
					throw new ArgumentOutOfRangeException(nameof(documentGesture));
			}
		}

		///<summary>Sends a save that moves findings; when the API does not know the image's size, it is given and the save sent again.</summary>
		private static ApiResponse<JsonObject> SaveAskingSize(long docNum,Func<Size>? funcGetSize,Func<ApiResponse<JsonObject>> funcSave) {
			try {
				return funcSave();
			}
			catch(ApiException ex) when(ex.Code=="image_size_required" && funcGetSize!=null) {
				Size size=funcGetSize();
				if(size.IsEmpty) {
					throw;
				}
				PrepareSize(docNum,size);
				return funcSave();
			}
		}
		#endregion Changes

		#region Signature and note
		///<summary>Saves the note, and what was done in the signature box (ToSent; null for nothing), of a document the window opened as documentOld. The API seals the signature
		///over the file as it reads it and the note. Returns false when there was nothing to save. The document then has the note and the signature as they are stored.</summary>
		public static bool Sign(Document document,Document documentOld,JsonObject? signature) {
			return ImagesCalls.WhileThere(What,() => SaveSignature(document,documentOld,signature));
		}

		private static bool SaveSignature(Document document,Document documentOld,JsonObject? signature) {
			JsonObject body=signature?.DeepClone().AsObject()??new JsonObject();
			if((document.Note??"")!=(documentOld.Note??"")) {
				body[nameof(Document.Note)]=document.Note??"";
			}
			if(body.Count==0) {
				return false;
			}
			(JsonObject answer,string eTag)=ImagesCalls.ReadWhole(ApiOperations.GetDocument,_pathName,document.DocNum);
			Document documentStored=ToDocument(answer,ApiOperations.GetDocument);
			if(!ImagesCalls.IsSameButLineEnds(documentStored.Note,documentOld.Note) || documentStored.Signature!=(documentOld.Signature??"")) {
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SignDocument,What);
			}
			Document documentSaved=ToDocument(ImagesCalls.Save<JsonObject>(document,ApiOperations.SignDocument,body,ImagesCalls.Path(_pathName,document.DocNum),eTag,What).Value!,
				ApiOperations.SignDocument);
			document.Note=documentSaved.Note;
			document.Signature=documentSaved.Signature;
			document.SigIsTopaz=documentSaved.SigIsTopaz;
			document.DateTStamp=documentSaved.DateTStamp;
			return true;
		}

		///<summary>What was done in the box. keyText: ImageStore.GetHashString of the document with its new note, which is what a pad encrypts over.</summary>
		public static JsonObject ToSent(bool isBlank,bool isTopaz,Func<string,string> funcGetSignature,List<List<PointF>>? listStrokes,SizeF sizeBox,string keyText) {
			JsonObject sent=ChartLetterSaves.ToSent(isBlank,isTopaz,funcGetSignature,listStrokes,sizeBox,keyText);
			if(sent["Device"] is JsonObject jsonObjectDevice) {
				jsonObjectDevice["KeyText"]=Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(keyText));//its 16 characters
			}
			return sent;
		}
		#endregion Signature and note

		#region A file kept in the note
		///<summary>Makes a real file of the one that an interface left in the document's note. imageFile: the file that was fetched, for a note with an address; null for a note
		///that has the content itself. The document keeps its number.</summary>
		public static Document ConvertNote(Document document,ImageFile? imageFile,string extension) {
			JsonObject body=new JsonObject();
			Guid fileKey=Guid.NewGuid();
			if(imageFile!=null) {
				body[nameof(Document.FileName)]=ImagesCalls.SendFile<DocumentFileStored>(ApiOperations.UploadDocumentFile,"Document",
					new JsonObject { [nameof(Document.PatNum)]=document.PatNum,["Extension"]=extension,["Origin"]=nameof(DocumentOrigin.NoteFile) },imageFile,fileKey).Value!.FileName;
			}
			try {
				return ToDocument(ImagesCalls.WhileThere(What,() => ImagesCalls.Save<JsonObject>(new object(),ApiOperations.ConvertDocumentNote,body,
					ImagesCalls.Path(_pathName,document.DocNum),what:What)).Value!,ApiOperations.ConvertDocumentNote);
			}
			catch(ApiException ex) when(imageFile!=null && !ImagesCalls.IsWithoutAnswer(ex)) {
				DiscardFile(fileKey);
				throw;
			}
		}
		#endregion A file kept in the note

		#region Brightness, contrast, filters, a video's trim
		///<summary>Saves an image's window and filters, null for what did not change. The last of two who change the same wins, as always. False when the user may not change the
		///image (any more), or it is gone.</summary>
		public static bool Adjust(long docNum,(int min,int max)? window,ImageAdjustSettings? imageAdjustSettings) {
			JsonObject item=new JsonObject();
			if(window!=null) {
				item[nameof(Document.WindowingMin)]=window.Value.min;
				item[nameof(Document.WindowingMax)]=window.Value.max;
			}
			if(imageAdjustSettings!=null) {
				item["Filters"]=new JsonObject { ["Gamma"]=imageAdjustSettings.Gamma,["Sharpen"]=imageAdjustSettings.Sharpen,["Smooth"]=imageAdjustSettings.Smooth.ToString(),
					["IsAutoContrast"]=imageAdjustSettings.IsAutoContrast,["IsInverted"]=imageAdjustSettings.IsInverted };
			}
			return item.Count==0 || SaveAdjustment(docNum,item);
		}

		///<summary>Which part of a video plays; both 0 for all of it.</summary>
		public static bool Trim(long docNum,int startMs,int endMs) {
			return SaveAdjustment(docNum,new JsonObject { ["Trim"]=new JsonObject { ["StartMs"]=startMs,["EndMs"]=endMs } });
		}

		private static bool SaveAdjustment(long docNum,JsonObject item) {
			item[_pathName]=docNum;
			ImageAdjustmentsSaved imageAdjustmentsSaved=ImagesCalls.Save<ImageAdjustmentsSaved>(new object(),ApiOperations.SaveImageAdjustments,
				new JsonObject { ["Items"]=new JsonArray(item) }).Value!;
			if(imageAdjustmentsSaved.Items.Count!=1) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveImageAdjustments.OperationId,"Items");
			}
			return imageAdjustmentsSaved.Items[0].Saved;
		}
		#endregion Brightness, contrast, filters, a video's trim

		#region Worked out from the pixels
		///<summary>Stores the crop of an image from an old version of the program, converted (ImageHelper.ConvertCropIfNeeded). Nobody waits for it: the image shows right
		///without it, and it is stored the next time else.</summary>
		public static void PrepareCrop(Document document) {
			JsonObject crop=new JsonObject { ["CropX"]=document.CropX,["CropY"]=document.CropY,["CropW"]=document.CropW,["CropH"]=document.CropH };
			ImagesCalls.Background.Run(() => Prepare(document.DocNum,"Crop",crop));
		}

		///<summary>The first window of a DICOM image that has none.</summary>
		public static Document PrepareWindow(long docNum,int windowingMin,int windowingMax) {
			return Prepare(docNum,"Window",new JsonObject { [nameof(Document.WindowingMin)]=windowingMin,[nameof(Document.WindowingMax)]=windowingMax });
		}

		///<summary>The image's own size, before crop and rotation, which the API asks for (image_size_required) when it cannot read it from the file.</summary>
		internal static void PrepareSize(long docNum,Size size) {
			Prepare(docNum,"Size",new JsonObject { ["PixelWidth"]=size.Width,["PixelHeight"]=size.Height });
		}

		private static Document Prepare(long docNum,string part,JsonObject jsonObject) {
			JsonObject body=new JsonObject { [part]=jsonObject };
			return ToDocument(ImagesCalls.Save<JsonObject>(new object(),ApiOperations.PrepareDocumentImage,body,ImagesCalls.Path(_pathName,docNum)).Value!,
				ApiOperations.PrepareDocumentImage);
		}
		#endregion Worked out from the pixels

		#region Files put into the folder by others
		///<summary>Records the files somebody put into the patient's folder outside of the program, and puts documents whose category is gone into the first. funcGetWindow: the
		///window of a new DICOM image, null when it cannot be read. Returns how many are new.</summary>
		public static int Adopt(long patNum,Func<Document,(int min,int max)?> funcGetWindow) {
			JsonObject answer=ImagesCalls.Save<JsonObject>(new object(),ApiOperations.AdoptPatientFiles,new JsonObject { [nameof(Document.PatNum)]=patNum }).Value!;
			List<Document> listDocuments=(answer["Items"] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.AdoptPatientFiles.OperationId,"Items"))
				.Select(x => ToDocument(x as JsonObject,ApiOperations.AdoptPatientFiles)).ToList();
			foreach(Document document in listDocuments.Where(x => x.WindowingMax==0 && ImageHelper.IsDicomPath(x.FileName))) {
				(int min,int max)? window=funcGetWindow(document);
				if(window!=null) {
					PrepareWindow(document.DocNum,window.Value.min,window.Value.max);
				}
			}
			return listDocuments.Count;
		}
		#endregion Files put into the folder by others

		#region Delete
		///<summary>Deletes the documents, each with its file, its drawings and the other image of its pair. isCancelled: the user made it just now and closed the window that asks
		///for its details without saving. One that is gone already is no error. Throws ApiException at the first that is refused. funcGetSheetDates: the dates of the sheets that
		///show an image or the other one of its pair, asked for only when that is why; null reads them from the database.</summary>
		public static void Delete(IEnumerable<Document> enumerableDocuments,bool isCancelled=false,Func<Document,List<DateTime>>? funcGetSheetDates=null) {
			foreach(Document document in enumerableDocuments.Where(x => x!=null)) {
				try {
					string eTag=ImagesCalls.ReadWhole(ApiOperations.GetDocument,_pathName,document.DocNum).eTag;
					ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteDocument,null,ImagesCalls.Path(_pathName,document.DocNum),eTag,What,
						query:isCancelled ? new[] { new KeyValuePair<string,string>("Reason","Cancelled") } : null);
				}
				catch(ApiException ex) when(ex.Status==404) {
					ApiLog.Write("MA-ROUTE-IMAGES: image "+document.DocNum.ToString(CultureInfo.InvariantCulture)+" was gone already: "+ex.ToLogLine());
				}
				catch(ApiException ex) when(ImagesCalls.IsOnASheet(ex)) {
					throw MakeOnASheet(ex,new[] { document },funcGetSheetDates)??ex;
				}
			}
		}

		///<summary>As ImageStore.DeleteDocuments says it: the sheets of the first of these images that is on one. Null when none is, any more.</summary>
		internal static ApiException? MakeOnASheet(ApiException ex,IEnumerable<Document> enumerableDocuments,Func<Document,List<DateTime>>? funcGetSheetDates) {
			List<DateTime>? listDates=enumerableDocuments.Select(funcGetSheetDates??GetSheetDates).FirstOrDefault(x => x.Count>0);
			return listDates==null ? null
				: ImagesCalls.MakeOnASheet(ex,Lans.g("ContrImages","Cannot delete image, it is referenced by sheets with the following dates"),listDates);
		}

		private static List<DateTime> GetSheetDates(Document document) {
			return new[] { document }.Concat(DocumentPairs.GetPartners(new[] { document })).Select(x => Sheets.GetForDocument(x.DocNum)).FirstOrDefault(x => x.Count>0)
				?.Select(x => x.DateTimeSheet).ToList()??new List<DateTime>();
		}
		#endregion Delete

		///<summary>After a refusal: gives the document the window shows back what it was before the gesture.</summary>
		public static void PutBack(Document document,Document documentOld) {
			foreach(ApiRowField apiRowField in FormTables.Document.Fields) {
				apiRowField.FieldInfo.SetValue(document,apiRowField.FieldInfo.GetValue(documentOld));
			}
		}

		///<summary>READS-IMAGES: the whole record, its note too, for the one case in which the note holds a file. Throws ApiException.</summary>
		public static Document ReadWhole(long docNum) {
			return ToDocument(ImagesCalls.WhileThere(What,() => ImagesCalls.ReadWhole(ApiOperations.GetDocument,_pathName,docNum)).answer,ApiOperations.GetDocument);
		}

		///<summary>An answer's document as the program's class. The file itself is never in it.</summary>
		public static Document ToDocument(JsonObject? answer,ApiOperation apiOperation) {
			Document document=ImagesCalls.ToRow<Document>(answer,apiOperation,"the document");
			document.RawBase64="";
			document.Thumbnail="";
			document.ChartLetterHash="";
			return document;
		}
	}
}
