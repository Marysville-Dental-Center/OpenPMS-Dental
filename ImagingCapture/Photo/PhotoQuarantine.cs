// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CodeBase;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Photo {
	///<summary>A photo of a camera session that could not be saved to the patient's images, kept on this computer with what it was for.</summary>
	public sealed class PhotoUnsaved {
		///<summary>The .jpg; the sidecar is the same name with .txt.</summary>
		public string PathImage { get; set; }="";
		public long PatNum { get; set; }
		public string PatientName { get; set; }="";
		public long MountNum { get; set; }
		public long MountItemNum { get; set; }
		public string Slot { get; set; }="";
		public bool IsFlipped { get; set; }
		public int DegreesRotated { get; set; }
		public string ToothNumbers { get; set; }="";
		public long CategoryDefNum { get; set; }
		public DateTime DateTimeTaken { get; set; }
		public string Reason { get; set; }="";
		///<summary>A video's length in seconds when known, else 0.</summary>
		public int DurationSeconds { get; set; }
		///<summary>MA-ROUTE-IMAGES: the key the photo is filed by, once for good; Empty for one from before there were keys.</summary>
		public Guid CaptureKey { get; set; }
		///<summary>The earlier photo of the same view (PhotoShotPlan.ViewOfDocNum); 0 for none.</summary>
		public long ViewOfDocNum { get; set; }
		///<summary>The camera session still shows it, with Again and Next: until then List leaves it out, so that nothing else files it. When the program stopped in between it is filed after that, as any photo
		///that waits. MinValue: not held.</summary>
		public DateTime DateTimeHeldUntil { get; set; }
		///<summary>Thrown away, or filed already, while its file was in use: nobody files it any more, and it is deleted when that is possible.</summary>
		public bool IsDiscarded { get; set; }
		///<summary>The user (UserNum) who took it; 0 when not recorded.</summary>
		public long TakenByUserNum { get; set; }
		///<summary>MA-ROUTE-IMAGES: the OpenPMS API could not be reached: filed by itself while who took it is signed in (WaitingCaptures).</summary>
		public bool IsWaiting { get; set; }

		public string PathSidecar => Path.ChangeExtension(PathImage,".txt");
	}

	///<summary>The camera session's quarantine (owner imaging design, camera and video, section 6, "Photo could not be saved"; IMG-P4b-3): a photo
	///whose save failed is written as a JPEG with a text sidecar to %ProgramData%\OpenPMS-Dental\Imaging\Photos\unsaved, the protected Imaging
	///folder of capture.ini and the X-ray capture quarantine, and is filed later (Camera, Unsaved photos) to the patient it was taken for: into
	///its slot when that is still empty, else unmounted. The X-ray quarantine stays as it is; its recovery reads radiographs only.</summary>
	public static class PhotoQuarantine {
		public const string Subfolder=@"Photos\unsaved";
		private const string SidecarHeader="Open PMS - Dental camera session: a photo that could not be saved to the patient's images.";

		///<summary>The folder, or null when the Imaging folder is unknown.</summary>
		public static string GetFolder() {
			string pathConfig=LocalCaptureConfig.DefaultPath;
			return pathConfig==null ? null : Path.Combine(Path.GetDirectoryName(pathConfig),Subfolder);
		}

		///<summary>Writes the photo and its sidecar. Returns the image path, or null with error. Never throws.</summary>
		public static string Write(Bitmap bitmap,PhotoUnsaved photoUnsaved,out string error) {
			error="";
			try {
				string errorFolder;
				if(!LocalCaptureConfig.EnsureImagingFolder(Subfolder,out errorFolder)) {
					error="The folder for unsaved photos is not usable. "+errorFolder;
					return null;
				}
				return WriteToFolder(GetFolder(),bitmap,photoUnsaved,out error);
			}
			catch(Exception ex) {
				error=ex.Message;
				return null;
			}
		}

		///<summary>Write into folder (tests use a folder of their own).</summary>
		public static string WriteToFolder(string folder,Bitmap bitmap,PhotoUnsaved photoUnsaved,out string error) {
			error="";
			try {
				Directory.CreateDirectory(folder);
				string baseName=photoUnsaved.DateTimeTaken.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)+"_P"
					+photoUnsaved.PatNum.ToString(CultureInfo.InvariantCulture);
				string pathImage=Path.Combine(folder,baseName+".jpg");
				for(int i=2;File.Exists(pathImage);i++) {
					pathImage=Path.Combine(folder,baseName+"_"+i.ToString(CultureInfo.InvariantCulture)+".jpg");
				}
				ImageCodecInfo imageCodecInfo=ImageCodecInfo.GetImageEncoders().First(x => x.MimeType=="image/jpeg");
				using(EncoderParameters encoderParameters=new EncoderParameters(1)) {
					encoderParameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,100L);//as ImageStore.Import saves a photo
					bitmap.Save(pathImage,imageCodecInfo,encoderParameters);
				}
				photoUnsaved.PathImage=pathImage;
				File.WriteAllText(photoUnsaved.PathSidecar,BuildSidecar(photoUnsaved),Encoding.UTF8);
				return pathImage;
			}
			catch(Exception ex) {
				error=ex.Message;
				return null;
			}
		}

		public static string BuildSidecar(PhotoUnsaved photoUnsaved) {
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.AppendLine(SidecarHeader);
			void Add(string key,string value) {
				stringBuilder.AppendLine(key+"="+(value??"").Replace("\r"," ").Replace("\n"," "));
			}
			Add("PatNum",photoUnsaved.PatNum.ToString(CultureInfo.InvariantCulture));
			Add("Patient",photoUnsaved.PatientName);
			Add("MountNum",photoUnsaved.MountNum.ToString(CultureInfo.InvariantCulture));
			Add("MountItemNum",photoUnsaved.MountItemNum.ToString(CultureInfo.InvariantCulture));
			Add("Slot",photoUnsaved.Slot);
			Add("IsFlipped",photoUnsaved.IsFlipped ? "1" : "0");
			Add("DegreesRotated",photoUnsaved.DegreesRotated.ToString(CultureInfo.InvariantCulture));
			Add("ToothNumbers",photoUnsaved.ToothNumbers);
			Add("CategoryDefNum",photoUnsaved.CategoryDefNum.ToString(CultureInfo.InvariantCulture));
			Add("Taken",photoUnsaved.DateTimeTaken.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
			Add("Computer",Environment.MachineName);
			Add("Reason",photoUnsaved.Reason);
			if(photoUnsaved.DurationSeconds>0) {
				Add("DurationSeconds",photoUnsaved.DurationSeconds.ToString(CultureInfo.InvariantCulture));
			}
			if(photoUnsaved.CaptureKey!=Guid.Empty) {
				Add("CaptureKey",photoUnsaved.CaptureKey.ToString("D"));
			}
			if(photoUnsaved.ViewOfDocNum!=0) {
				Add("ViewOfDocNum",photoUnsaved.ViewOfDocNum.ToString(CultureInfo.InvariantCulture));
			}
			if(photoUnsaved.DateTimeHeldUntil.Year>1880) {
				Add("HeldUntil",photoUnsaved.DateTimeHeldUntil.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
			}
			if(photoUnsaved.TakenByUserNum!=0) {
				Add("TakenByUserNum",photoUnsaved.TakenByUserNum.ToString(CultureInfo.InvariantCulture));
			}
			if(photoUnsaved.IsDiscarded) {
				Add("Discarded","1");
			}
			if(photoUnsaved.IsWaiting) {
				Add("Waiting","1");
			}
			return stringBuilder.ToString();
		}

		///<summary>MA-ROUTE-IMAGES: writes what is known of a kept photo again: whether it waits, and why it was not saved. False when that could not be written.</summary>
		public static bool Rewrite(PhotoUnsaved photoUnsaved) {
			try {
				File.WriteAllText(photoUnsaved.PathSidecar,BuildSidecar(photoUnsaved),Encoding.UTF8);
				return true;
			}
			catch(Exception ex) {
				ex.DoNothing();
				return false;
			}
		}

		///<summary>Removes a photo that is in the patient's images now. False when a file stays.</summary>
		public static bool Remove(PhotoUnsaved photoUnsaved) {
			return VideoFiles.Delete(photoUnsaved.PathImage);
		}

		///<summary>Nobody files this photo any more, also when its file can't be deleted now because something else, such as a virus scanner, has it open.</summary>
		public static void Discard(PhotoUnsaved photoUnsaved) {
			photoUnsaved.IsDiscarded=true;
			Rewrite(photoUnsaved);//before the delete: that may end half-way
			Remove(photoUnsaved);
		}

		///<summary>The sidecar's fields, or null when it is not one of these sidecars.</summary>
		public static PhotoUnsaved ParseSidecar(string text,string pathImage) {
			if(text==null || !text.StartsWith(SidecarHeader,StringComparison.Ordinal)) {
				return null;
			}
			Dictionary<string,string> dict=new Dictionary<string,string>();
			foreach(string line in text.Replace("\r\n","\n").Split('\n')) {
				int idx=line.IndexOf('=');
				if(idx>0) {
					dict[line.Substring(0,idx)]=line.Substring(idx+1);
				}
			}
			string Get(string key) {
				return dict.TryGetValue(key,out string value) ? value : "";
			}
			long.TryParse(Get("PatNum"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long patNum);
			long.TryParse(Get("MountNum"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long mountNum);
			long.TryParse(Get("MountItemNum"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long mountItemNum);
			int.TryParse(Get("DegreesRotated"),NumberStyles.Integer,CultureInfo.InvariantCulture,out int degreesRotated);
			long.TryParse(Get("CategoryDefNum"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long categoryDefNum);
			DateTime.TryParseExact(Get("Taken"),"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTimeTaken);
			int.TryParse(Get("DurationSeconds"),NumberStyles.Integer,CultureInfo.InvariantCulture,out int durationSeconds);
			if(patNum<=0) {
				return null;
			}
			Guid.TryParse(Get("CaptureKey"),out Guid captureKey);
			long.TryParse(Get("TakenByUserNum"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long takenByUserNum);
			long.TryParse(Get("ViewOfDocNum"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long viewOfDocNum);
			DateTime.TryParseExact(Get("HeldUntil"),"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTimeHeldUntil);
			return new PhotoUnsaved {
				PathImage=pathImage,PatNum=patNum,PatientName=Get("Patient"),MountNum=mountNum,MountItemNum=mountItemNum,Slot=Get("Slot"),
				IsFlipped=Get("IsFlipped")=="1",DegreesRotated=degreesRotated,ToothNumbers=Get("ToothNumbers"),CategoryDefNum=categoryDefNum,
				DateTimeTaken=dateTimeTaken,Reason=Get("Reason"),DurationSeconds=durationSeconds,
				CaptureKey=captureKey,ViewOfDocNum=viewOfDocNum,DateTimeHeldUntil=dateTimeHeldUntil,IsDiscarded=Get("Discarded")=="1",TakenByUserNum=takenByUserNum,IsWaiting=Get("Waiting")=="1",
			};
		}

		///<summary>The unsaved photos in folder (null: the default folder), oldest first. Never throws.</summary>
		public static List<PhotoUnsaved> List(string folder=null) {
			List<PhotoUnsaved> listPhotos=new List<PhotoUnsaved>();
			try {
				folder=folder??GetFolder();
				if(folder==null || !Directory.Exists(folder)) {
					return listPhotos;
				}
				//photos, and videos whose recording could not be saved (VideoFiles)
				foreach(string pathImage in Directory.GetFiles(folder,"*.jpg").Concat(Directory.GetFiles(folder,"*.mp4")).OrderBy(x => x,StringComparer.OrdinalIgnoreCase)) {
					string pathSidecar=Path.ChangeExtension(pathImage,".txt");
					if(!File.Exists(pathSidecar)) {
						continue;
					}
					PhotoUnsaved photoUnsaved=ParseSidecar(File.ReadAllText(pathSidecar),pathImage);
					if(photoUnsaved!=null && photoUnsaved.IsDiscarded) {
						Remove(photoUnsaved);
						continue;
					}
					if(photoUnsaved!=null && photoUnsaved.DateTimeHeldUntil<=DateTime.Now) {
						listPhotos.Add(photoUnsaved);
					}
				}
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			return listPhotos;
		}

		///<summary>A video: imported unmounted with its teeth and the time it started (IMG-P4c), then the files go.</summary>
		private static string FileVideo(IPhotoStore store,PhotoUnsaved photoUnsaved,out bool isFiled,out bool isWaiting,bool isByPerson) {
			isFiled=false;
			isWaiting=false;
			if(!System.IO.File.Exists(photoUnsaved.PathImage)) {
				return "The video file is missing.";
			}
			string error;
			Document document=VideoFiles.Import(store,photoUnsaved.PathImage,photoUnsaved.PatNum,photoUnsaved.CategoryDefNum,photoUnsaved.ToothNumbers,
				photoUnsaved.DateTimeTaken,TimeSpan.FromSeconds(photoUnsaved.DurationSeconds),out error,out isWaiting,photoUnsaved.CaptureKey,isByPerson);
			if(document==null) {
				return error;
			}
			isFiled=true;
			if(!VideoFiles.Delete(photoUnsaved.PathImage)) {
				return "Filed, but the files could not be removed (file them again only after checking the patient's images).";
			}
			return error;
		}

		///<summary>Files one unsaved photo to its patient, with the time it was taken: into its slot when the slot is still empty and its mount
		///belongs to the same patient, else unmounted in the same category; then removes the files. isFiled: a document was made (the files are
		///then removed). Returns "" when filed as planned; otherwise why not, or a warning when it was filed but not placed.</summary>
		public static string FileOne(IPhotoStore store,PhotoUnsaved photoUnsaved,out bool isFiled) {
			return FileOne(store,photoUnsaved,out isFiled,out _);
		}

		///<summary>isWaiting: MA-ROUTE-IMAGES: not filed, because the OpenPMS API could not be reached. isByPerson: false when it is sent by itself (WaitingCaptures).</summary>
		public static string FileOne(IPhotoStore store,PhotoUnsaved photoUnsaved,out bool isFiled,out bool isWaiting,bool isByPerson=true) {
			isFiled=false;
			isWaiting=false;
			if(string.Equals(Path.GetExtension(photoUnsaved.PathImage),".mp4",StringComparison.OrdinalIgnoreCase)) {
				return FileVideo(store,photoUnsaved,out isFiled,out isWaiting,isByPerson);
			}
			string warning="";
			Bitmap bitmap;
			try {
				using(Bitmap bitmapFile=new Bitmap(photoUnsaved.PathImage)) {
					bitmap=new Bitmap(bitmapFile);//not locking the file
				}
			}
			catch(Exception ex) {
				return "The photo file could not be read: "+ex.Message;
			}
			using(bitmap) {
				PhotoShotPlan plan=new PhotoShotPlan { MountItemNum=0,IsFlipped=photoUnsaved.IsFlipped,DegreesRotated=photoUnsaved.DegreesRotated,
					ToothNumbers=photoUnsaved.ToothNumbers??"",GuideLabel=photoUnsaved.Slot??"",DateTimeTaken=photoUnsaved.DateTimeTaken,CaptureKey=photoUnsaved.CaptureKey,
					IsByPerson=isByPerson,ViewOfDocNum=photoUnsaved.ViewOfDocNum };
				if(photoUnsaved.MountNum!=0 && photoUnsaved.MountItemNum!=0) {
					PhotoMountState photoMountState=store.GetMountState(photoUnsaved.MountNum);
					//Only the patient's own mount: a deleted mount's number could be given again to another patient's mount.
					PhotoSlot slot=photoMountState==null || photoMountState.Mount.PatNum!=photoUnsaved.PatNum ? null
						: photoMountState.ListSlots.FirstOrDefault(x => x.MountItemNum==photoUnsaved.MountItemNum);
					if(slot!=null && !slot.IsFilled) {
						plan.MountItemNum=slot.MountItemNum;
						plan.MountNum=photoUnsaved.MountNum;
					}
				}
				PhotoSaveResult result=PhotoSaver.Save(store,bitmap,plan,photoUnsaved.PatNum,photoUnsaved.CategoryDefNum);
				if(result.Document==null) {
					isWaiting=result.IsWaiting;
					return result.Error;
				}
				isFiled=true;
				warning=result.Error;//filed, but its slot, flip, rotation, teeth or time could not be set
			}
			try {
				System.IO.File.Delete(photoUnsaved.PathImage);
				System.IO.File.Delete(photoUnsaved.PathSidecar);
			}
			catch(Exception ex) {
				return "Filed, but the files could not be removed (file them again only after checking the patient's images): "+ex.Message;
			}
			return warning;
		}
	}
}
