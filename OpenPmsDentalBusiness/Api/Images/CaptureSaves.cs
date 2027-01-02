// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2): an image that was just taken, an X-ray, a photo, a video or a scan, filed through the OpenPMS API in one save: its file or
// files, its place, its pair and its lines in the security log. The key of a capture is made once, so that however often it is sent it is in the chart once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>One file of a capture: the image, or one of a pair.</summary>
	public sealed class CaptureImage {
		///<summary>Single, or Original and Display.</summary>
		public string Role { get; set; }="Single";
		public ImageFile File { get; set; }=null!;
		///<summary>".png"</summary>
		public string Extension { get; set; }="";
		public long DocCategory { get; set; }
		///<summary>Of an Original.</summary>
		public string Description { get; set; }="";
		public int WindowingMin { get; set; }
		public int WindowingMax { get; set; }
	}

	///<summary>How a person files an image that was kept on a computer.</summary>
	public sealed class CaptureRecovery {
		///<summary>Assigned (from the unassigned captures), Recovered (from the copies each computer keeps) or Reassigned (to another patient).</summary>
		public string Kind { get; set; }="Assigned";
		public long PatNumFrom { get; set; }
		public string Reason { get; set; }="";
		public DateTime ReceivedAt { get; set; }
		public long TakenByUserNum { get; set; }
		///<summary>The file in words, never a patient's name.</summary>
		public string Text { get; set; }="";
		public string CopyText { get; set; }="";
	}

	///<summary>What is filed. A slot (MountItemNum), or a new unmounted item (IsExtra, with MountItemNum the slot it was meant for), or without a mount a single image.</summary>
	public sealed class CaptureToFile {
		public Guid CaptureKey { get; set; }
		public long PatNum { get; set; }
		public long MountNum { get; set; }
		public long MountItemNum { get; set; }
		public bool IsExtra { get; set; }
		public List<CaptureImage> ListImages { get; set; }=new List<CaptureImage>();
		public DateTime DateCreated { get; set; }
		///<summary>0: the patient's image has none, and the mount keeps its own.</summary>
		public long ProvNum { get; set; }
		public ImageType ImgType { get; set; }=ImageType.Radiograph;
		public bool PrintHeading { get; set; }
		///<summary>Of a single image, or of an extra one whose slot is not named; an image in a slot has the slot's, unless IsOwnTeethAndRotation.</summary>
		public string ToothNumbers { get; set; }="";
		///<summary>With IsOwnTeethAndRotation.</summary>
		public int DegreesRotated { get; set; }
		///<summary>A photo: ToothNumbers, also none, and DegreesRotated are the ones that were chosen when it was taken, wherever it goes.</summary>
		public bool IsOwnTeethAndRotation { get; set; }
		///<summary>A photo taken in a mirror. The mount's own flip comes besides.</summary>
		public bool IsFlipped { get; set; }
		///<summary>"Incomplete image", for example. Also of an image in a slot (CaptureSaves.File).</summary>
		public string Description { get; set; }="";
		public long ImagingDeviceNum { get; set; }
		public string CaptureId { get; set; }="";
		public string Rendering { get; set; }="";
		public string Adjustments { get; set; }="";
		///<summary>The device and how the image came, for the security log; "" for none.</summary>
		public string LogText { get; set; }="";
		///<summary>Null for an image filed by who took it.</summary>
		public CaptureRecovery? Recovery { get; set; }
		///<summary>The earlier image that lay over the live picture when this one was taken; 0 for none. Only for a server that knows it (ImageShareCalls.IsServed).</summary>
		public long ViewOfDocNum { get; set; }
		///<summary>A person files it now, from what is kept on the computer; always so with Recovery. An image that somebody deleted from the chart is then filed again; by itself
		///it never comes back.</summary>
		public bool IsByPerson { get; set; }
	}

	public sealed class CaptureFiled {
		public Document Document { get; set; }=null!;
		///<summary>The 16-bit original of a pair.</summary>
		public Document? DocumentOriginal { get; set; }
		///<summary>The slot, or the new unmounted item.</summary>
		public MountItem? MountItem { get; set; }
		///<summary>It was in the chart already: an earlier save, whose answer was lost.</summary>
		public bool IsRepeated { get; set; }
		///<summary>Whose chart has it (Document.PatNum), when the patient was merged into another meanwhile and the API told the name. Shown only, never logged or stored.</summary>
		public string? NameOfKept { get; set; }
	}

	public static class CaptureSaves {
		public const string What="image";
		private const string KindReassigned="Reassigned";
		private const int _lengthLogTextMax=2000;
		internal const int LengthTextMax=1000;
		private const int _lengthShortMax=255;
		///<summary>How often a person can file the same image again after it was deleted from the chart.</summary>
		private const int _countAgainMax=20;
		public const string CodeDeleted="capture_deleted";
		public const string CodeMerged="patient_merged";
		///<summary>A server with this operation takes the description of an image in a slot with the image. An older one refuses it.</summary>
		private const string _operationIdWithSlotDescription="listSpeechRecordings";
		///<summary>Tests only: whether the server takes the description of an image in a slot.</summary>
		public static Func<bool>? FuncIsSlotDescriptionServedOverride { get; set; }

		///<summary>Files a capture. Throws ApiException: with IsToWait the caller keeps the image and sends the same later, by itself; with any other it keeps the image for a
		///person. Sent again with the same CaptureKey it is found, not doubled. One that was filed and then deleted from the chart is refused, unless a person files it
		///(IsByPerson, Recovery): it then gets the next of the keys that are made from its own, so the same filing sent twice is one image all the same.
		///A patient who was merged into another since: the API names whose chart was kept, and the image is filed there (Document.PatNum), with a key of its own and its file given again, as a file
		///belongs to the patient it was given for. Not one that a person reassigns: they choose again.</summary>
		public static CaptureFiled File(CaptureToFile captureToFile) {
			if(captureToFile.CaptureKey==Guid.Empty) {
				throw new InvalidOperationException("A capture is filed by its key.");
			}
			long patNum=captureToFile.PatNum;
			Guid captureKey=captureToFile.CaptureKey;
			HashSet<long> hashSetPatNums=new HashSet<long> { patNum };
			string? nameOfKept=null;
			while(true) {
				try {
					CaptureFiled captureFiled=File(captureToFile,patNum,captureKey);
					captureFiled.NameOfKept=nameOfKept;
					return captureFiled;
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeMerged && captureToFile.Recovery?.Kind!=KindReassigned) {
					long patNumKept=ex.PatNumKept;//after every further merge
					if(patNumKept<=0 || !hashSetPatNums.Add(patNumKept)) {
						throw;//nobody can say whose the chart is
					}
					ApiLog.Write("MA-ROUTE-IMAGES: patient "+patNum.ToString(CultureInfo.InvariantCulture)+" was merged, the image is filed for patient "+patNumKept.ToString(CultureInfo.InvariantCulture)
						+": "+ex.ToLogLine());
					patNum=patNumKept;
					nameOfKept=ex.NameOfKept;
					captureKey=MakeKey(captureToFile.CaptureKey.ToString("D"),"merged",patNum.ToString(CultureInfo.InvariantCulture));//the same at every try
				}
			}
		}

		private static CaptureFiled File(CaptureToFile captureToFile,long patNum,Guid captureKeyOfPatient) {
			Guid captureKey=captureKeyOfPatient;
			for(int i=1;;i++) {
				try {
					return FileOnce(captureToFile,patNum,captureKey);
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code==CodeDeleted && (captureToFile.IsByPerson || captureToFile.Recovery!=null) && i<=_countAgainMax) {
					ApiLog.Write("MA-ROUTE-IMAGES: a person files an image again that was deleted from the chart: "+ex.ToLogLine());
					captureKey=MakeKey(captureKeyOfPatient.ToString("D"),"again",i.ToString(CultureInfo.InvariantCulture));
				}
			}
		}

		private static CaptureFiled FileOnce(CaptureToFile captureToFile,long patNum,Guid captureKey) {
			JsonArray jsonArrayImages=new JsonArray();
			List<(Guid fileKey,string fileName)> listStored=new List<(Guid,string)>();
			foreach(CaptureImage captureImage in captureToFile.ListImages) {
				//The same file of the same capture has the same key at every try, also after the program was started again.
				Guid fileKey=MakeKey(captureKey.ToString("D"),patNum.ToString(CultureInfo.InvariantCulture),captureImage.Role,captureImage.File.Sha256);
				JsonObject recordFile=new JsonObject { [nameof(Document.PatNum)]=patNum,["Extension"]=captureImage.Extension };
				if(captureToFile.Recovery?.Kind==KindReassigned) {//to another patient: Image Edit is enough, for the file too
					recordFile["Reassign"]=new JsonObject { ["ReceivedAt"]=ToText(captureToFile.Recovery.ReceivedAt) };
				}
				string fileName;
				try {
					fileName=ImagesCalls.SendFile<DocumentFileStored>(ApiOperations.UploadDocumentFile,"Document",recordFile,captureImage.File,fileKey).Value!.FileName;
				}
				catch(ApiForbiddenException ex) when(ImagesCalls.IsUnnamed(ex)) {
					throw ImagesCalls.MakeNotGranted(ex,captureToFile.Recovery?.Kind==KindReassigned ? EnumPermType.ImageEdit : EnumPermType.ImageCreate);
				}
				listStored.Add((fileKey,fileName));
				JsonObject image=new JsonObject { ["Role"]=captureImage.Role,["FileKey"]=fileKey.ToString("D"),[nameof(Document.DocCategory)]=captureImage.DocCategory,
					[nameof(Document.WindowingMin)]=captureImage.WindowingMin,[nameof(Document.WindowingMax)]=captureImage.WindowingMax };
				AddText(image,nameof(Document.Description),captureImage.Description,_lengthShortMax);
				jsonArrayImages.Add((JsonNode)image);
			}
			//A file that is refused here is left in the store: filed by a person the capture has the same file, and the API gives one that nobody files to this capture.
			JsonObject answer;
			try {
				answer=ImagesCalls.Save<JsonObject>(new object(),ApiOperations.FileCapture,ToBody(captureToFile,patNum,captureKey,jsonArrayImages),what:What).Value!;
			}
			catch(ApiException ex) when(ex.Status==409 && (ex.Code==CodeDeleted || ex.Code==CodeMerged)) {
				foreach(Guid fileKey in listStored.Select(x => x.fileKey)) {
					DocumentSaves.DiscardFile(fileKey);//nothing is filed by this key, or for this patient, any more: left there, the API would file it by itself
				}
				throw;
			}
			CaptureFiled captureFiled=new CaptureFiled {
				Document=DocumentSaves.ToDocument(answer["Document"] as JsonObject,ApiOperations.FileCapture),
				DocumentOriginal=answer["DocumentOriginal"]==null ? null : DocumentSaves.ToDocument(answer["DocumentOriginal"] as JsonObject,ApiOperations.FileCapture),
				MountItem=answer["MountItem"]==null ? null : ImagesCalls.ToRow<MountItem>(answer["MountItem"],ApiOperations.FileCapture,"MountItem"),
				IsRepeated=(bool?)answer["IsRepeated"]??false,
			};
			if(captureFiled.IsRepeated) {
				foreach((Guid fileKey,string fileName) in listStored.Where(x => x.fileName!=captureFiled.Document.FileName && x.fileName!=captureFiled.DocumentOriginal?.FileName)) {
					DocumentSaves.DiscardFile(fileKey);//written anew, the picture has other bytes
				}
				if(captureFiled.Document.PatNum!=patNum) {
					throw ImagesCalls.MakeRefused(ApiOperations.FileCapture,409,"filed_for_other_patient",Lans.g("CaptureSaves","This image is already in another patient's chart, as image #")
						+captureFiled.Document.DocNum+Lans.g("CaptureSaves",". Move that image in the Imaging module instead."));
				}
			}
			if(captureToFile.Description!="" && IsInSlot(captureToFile) && captureFiled.Document.Description=="" && !IsSlotDescriptionServed()) {
				DescribeInSlot(captureFiled,captureToFile.Description);
			}
			return captureFiled;
		}

		private static bool IsInSlot(CaptureToFile captureToFile) {
			return captureToFile.MountNum!=0 && !captureToFile.IsExtra;
		}

		private static bool IsSlotDescriptionServed() {
			if(FuncIsSlotDescriptionServedOverride!=null) {
				return FuncIsSlotDescriptionServedOverride();
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsServed(systemCapabilities,new[] { _operationIdWithSlotDescription });
		}

		///<summary>For an older server: the image's own edit, right after. The image is in the chart already, so nothing that goes wrong here is an error of its save: without Image Edit, for example, the
		///chart does not say it, and the log and the warning at the time do.</summary>
		private static void DescribeInSlot(CaptureFiled captureFiled,string description) {
			Document document=captureFiled.Document.Copy();
			document.Description=Cut(description,_lengthShortMax);
			try {
				DocumentSaves.Change(document,captureFiled.Document,DocumentGesture.ItemInfo);
				captureFiled.Document=document;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-IMAGES: image "+document.DocNum.ToString(CultureInfo.InvariantCulture)+" is in its slot without its description: "+ex.ToLogLine());
			}
		}

		private static JsonObject ToBody(CaptureToFile captureToFile,long patNum,Guid captureKey,JsonArray jsonArrayImages) {
			JsonObject body=new JsonObject { ["CaptureKey"]=captureKey.ToString("D"),[nameof(Document.PatNum)]=patNum,["Images"]=jsonArrayImages,
				["ImgType"]=captureToFile.ImgType.ToString(),[nameof(Document.PrintHeading)]=captureToFile.PrintHeading,
				[nameof(Document.ProvNum)]=SetupListCalls.ToKey(captureToFile.ProvNum),[nameof(DocumentPair.ImagingDeviceNum)]=SetupListCalls.ToKey(captureToFile.ImagingDeviceNum) };
			if(captureToFile.MountNum!=0) {
				body[nameof(MountItem.MountNum)]=captureToFile.MountNum;
				if(captureToFile.IsExtra) {
					body["Extra"]=true;
				}
				if(captureToFile.MountItemNum!=0) {
					body[nameof(MountItem.MountItemNum)]=captureToFile.MountItemNum;
				}
			}
			if(captureToFile.DateCreated.Year>1880) {
				body[nameof(Document.DateCreated)]=ToText(captureToFile.DateCreated);
			}
			if(captureToFile.IsOwnTeethAndRotation) {
				body[nameof(Document.ToothNumbers)]=Cut(captureToFile.ToothNumbers,_lengthShortMax);
				if(captureToFile.DegreesRotated==0 || captureToFile.DegreesRotated==90 || captureToFile.DegreesRotated==180 || captureToFile.DegreesRotated==270) {
					body[nameof(Document.DegreesRotated)]=captureToFile.DegreesRotated;
				}
			}
			else if(captureToFile.MountItemNum==0) {
				AddText(body,nameof(Document.ToothNumbers),captureToFile.ToothNumbers,_lengthShortMax);
			}
			if(captureToFile.IsFlipped) {
				body[nameof(Document.IsFlipped)]=true;
			}
			if(captureToFile.ViewOfDocNum>0 && ImageShareCalls.IsServed()) {
				body["ViewOfDocNum"]=captureToFile.ViewOfDocNum;
			}
			if(!IsInSlot(captureToFile) || IsSlotDescriptionServed()) {
				AddText(body,nameof(Document.Description),captureToFile.Description,_lengthShortMax);
			}
			AddText(body,nameof(DocumentPair.CaptureId),captureToFile.CaptureId,_lengthShortMax);
			AddText(body,nameof(DocumentPair.Rendering),captureToFile.Rendering,_lengthShortMax);
			AddText(body,nameof(DocumentPair.Adjustments),captureToFile.Adjustments,int.MaxValue);
			AddText(body,"LogText",captureToFile.LogText,_lengthLogTextMax);
			if(captureToFile.Recovery!=null) {
				CaptureRecovery captureRecovery=captureToFile.Recovery;
				JsonObject recovery=new JsonObject { ["Kind"]=captureRecovery.Kind,["ReceivedAt"]=ToText(captureRecovery.ReceivedAt),["Text"]=Cut(captureRecovery.Text,LengthTextMax),
					["TakenByUserNum"]=SetupListCalls.ToKey(captureRecovery.TakenByUserNum) };
				if(captureRecovery.Kind==KindReassigned) {
					recovery["PatNumFrom"]=SetupListCalls.ToKey(captureRecovery.PatNumFrom);
					recovery["Reason"]=Cut(captureRecovery.Reason,LengthTextMax);
				}
				AddText(recovery,"CopyText",captureRecovery.CopyText,LengthTextMax);
				body["Recovery"]=recovery;
			}
			return body;
		}

		///<summary>The API, or the folder of the images, could not be reached, the session timed out while nobody was there, or someone else is saving the same: nobody has to decide anything, and
		///the image is sent again by itself.</summary>
		public static bool IsToWait(ApiException apiException) {
			return ApiSession.IsTimedOutException(apiException) || apiException.Status==0 || apiException.Status==502 || apiException.Status==503 || apiException.Status==504 || apiException.IsRecordBusy;
		}

		#region Retake, the slot's rotation, the log
		///<summary>The image leaves its slot for a new unmounted item, described "Retake:" and the slot, which is returned; the slot is empty then. session: Xray, Camera or
		///Module. The document has its new place afterwards.</summary>
		public static MountItem Retake(Document document,long mountNum,string session,Guid sessionKey) {
			return MountSaves.Retake(document,mountNum,session,sessionKey,isCheckOnly:false)!;
		}

		public static void SetSlotRotation(long mountItemNum,long mountDefNum,int degreesRotated) {
			ImagesCalls.Save<JsonObject>(new object(),ApiOperations.SetSlotRotation,new JsonObject { ["MountDefNum"]=mountDefNum,["DegreesRotated"]=degreesRotated },
				ImagesCalls.Path(nameof(MountItem.MountItemNum),mountItemNum),what:MountSaves.What);
		}

		///<summary>kind: Event, Summary, SummaryUpdated, SessionRefused or MountKept. Never a patient's name in the text.</summary>
		public static void LogEvent(string kind,long patNum,string text) {
			ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.LogCaptureEvent,new JsonObject { ["Kind"]=kind,[nameof(Document.PatNum)]=patNum,
				["Text"]=Cut(text,_lengthLogTextMax) });
		}

		///<summary>Before staff discard an image that is kept on a computer. Refused, or without an answer, it stays there.</summary>
		public static void LogDiscarded(long patNum,DateTime receivedAt,string text) {
			ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.LogCaptureDiscarded,new JsonObject { [nameof(Document.PatNum)]=SetupListCalls.ToKey(patNum),
				["ReceivedAt"]=ToText(receivedAt),["Text"]=Cut(text,LengthTextMax) });
		}
		#endregion Retake, the slot's rotation, the log

		///<summary>The same parts always give the same key, on every computer: 128 bits of their SHA-256.</summary>
		public static Guid MakeKey(params string[] arrayParts) {
			return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",arrayParts))).AsSpan(0,16));
		}

		private static void AddText(JsonObject jsonObject,string field,string text,int lengthMax) {
			if(!string.IsNullOrEmpty(text)) {
				jsonObject[field]=Cut(text,lengthMax);
			}
		}

		internal static string Cut(string text,int lengthMax) {
			return text.Length<=lengthMax ? text : text.Substring(0,lengthMax);
		}

		private static string? ToText(DateTime dateTime) {
			return PracticeClock.ToApiText(dateTime);
		}
	}
}
