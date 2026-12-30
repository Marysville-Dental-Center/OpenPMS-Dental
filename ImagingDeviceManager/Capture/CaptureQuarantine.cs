// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using ImagingDeviceManager.Acquire;
using ImagingDeviceManager.Imaging;
using ImagingDeviceManager.Journal;

namespace ImagingDeviceManager.Capture {
	///<summary>The capture quarantine as the windows outside this library see it (design 7.12 "Visibility"): the capture session window,
	///Test capture and FormVideo show "N unassigned captures on this computer" when they open while the folder is not empty, and after 30
	///days the count turns into a warning.</summary>
	public static class CaptureQuarantine {
		///<summary>BUGS-IMAGES 25: keeps an X-ray of the plain Mount/Acquire loop (no capture session) whose save failed, as the session keeps its
		///own: the pixels unchanged with a sidecar that says whose it is and where it was going, so Unassigned captures can assign it. Returns the
		///file's path, or null with error. Never throws.</summary>
		public static string Keep(Bitmap bitmap,CaptureUnsaved captureUnsaved,out string error) {
			return Keep(CaptureFolders.CreateDefault(),bitmap,captureUnsaved,DateTime.Now,out error);
		}

		internal static string Keep(CaptureFolders folders,Bitmap bitmap,CaptureUnsaved captureUnsaved,DateTime now,out string error) {
			try {
				byte[] bytes;
				using(MemoryStream memoryStream=new MemoryStream()) {
					bitmap.Save(memoryStream,ImageFormat.Bmp);
					bytes=memoryStream.ToArray();
				}
				byte[] dib=new byte[bytes.Length-CaptureFiles.BitmapFileHeaderSize];//a .bmp file is a 14-byte header and the packed DIB
				Array.Copy(bytes,CaptureFiles.BitmapFileHeaderSize,dib,0,dib.Length);
				CaptureImageFile file=CaptureImageFile.FromDib(DibImage.FromPackedDib(dib));
				CaptureRecord record=CaptureRecord.Create(now,captureUnsaved.Source,"");
				record.PatNum=captureUnsaved.PatNum;
				bool isSlot=captureUnsaved.MountNum!=0 && captureUnsaved.MountItemNum!=0;
				record.ListCaptureFields=new List<SidecarField> {
					new SidecarField("ImageKind",captureUnsaved.MountNum!=0 && !isSlot ? AcquiredImageKind.Extra.ToString() : AcquiredImageKind.Normal.ToString()),
					new SidecarField(CaptureSidecarKeys.MountNum,ToText(captureUnsaved.MountNum)),
					new SidecarField(CaptureSidecarKeys.MountItemNum,ToText(captureUnsaved.MountItemNum)),
					new SidecarField(CaptureSidecarKeys.SlotItemOrder,ToText(captureUnsaved.SlotItemOrder)),
					new SidecarField(CaptureSidecarKeys.ToothNumbers,captureUnsaved.ToothNumbers??""),
					new SidecarField(CaptureSidecarKeys.DocCategory,ToText(captureUnsaved.DocCategory)),
					new SidecarField(CaptureSidecarKeys.ImagingDeviceNum,ToText(captureUnsaved.ImagingDeviceNum)),
				};
				if(isSlot) {
					record.ListCaptureFields.Add(new SidecarField(CaptureSidecarKeys.SlotOfImage,"1"));
				}
				if(captureUnsaved.CaptureKey!=Guid.Empty) {
					record.ListCaptureFields.Add(new SidecarField(CaptureSidecarKeys.CaptureKey,captureUnsaved.CaptureKey.ToString("D")));
				}
				if(captureUnsaved.TakenByUserNum!=0) {
					record.ListCaptureFields.Add(new SidecarField(CaptureSidecarKeys.TakenByUserNum,ToText(captureUnsaved.TakenByUserNum)));
				}
				if(captureUnsaved.IsWaiting || captureUnsaved.CaptureKey!=Guid.Empty) {//with a key it was sent to the server
					record.ListCaptureFields.Add(new SidecarField(CaptureSidecarKeys.Waiting,captureUnsaved.IsWaiting ? "1" : "0"));
				}
				return new QuarantineWriter(folders).WriteSessionCapture(file,record,Guid.NewGuid(),captureUnsaved.PatNum,captureUnsaved.PatientName,
					captureUnsaved.Slot,"The save to the patient's images failed: "+captureUnsaved.Reason,null,out error);
			}
			catch(Exception ex) {
				error=ex.Message;
				return null;
			}
		}

		private static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The line about %ProgramData%\OpenPMS-Dental\Imaging\Capture\quarantine, or null when it holds no image. Never throws, and never
		///creates the folder.</summary>
		public static string GetUnassignedText() {
			return GetUnassignedText(CaptureFolders.CreateDefault(),DateTime.Now);
		}

		internal static string GetUnassignedText(CaptureFolders folders,DateTime now) {
			try {
				DateTime? oldest;
				int count=QuarantineWriter.CountImages(folders,out oldest);
				return CaptureNoticeText.UnassignedCaptures(count,oldest,now);
			}
			catch {
				return null;
			}
		}

		///<summary>The count, the oldest file and whether the count has turned into the warning (older than 30 days), for a window that shows the
		///line in a warning colour. Never throws, and never creates the folder.</summary>
		public static CaptureUnassignedInfo GetUnassignedInfo() {
			return GetUnassignedInfo(CaptureFolders.CreateDefault(),DateTime.Now);
		}

		internal static CaptureUnassignedInfo GetUnassignedInfo(CaptureFolders folders,DateTime now) {
			CaptureUnassignedInfo info=new CaptureUnassignedInfo();
			try {
				DateTime? oldest;
				info.Count=QuarantineWriter.CountImages(folders,out oldest);
				info.Oldest=oldest;
				info.IsOverdue=oldest!=null && (now-oldest.Value).TotalDays>CaptureNoticeText.UnassignedWarningDays;
				info.Text=CaptureNoticeText.UnassignedCaptures(info.Count,oldest,now);
			}
			catch {
			}
			return info;
		}
	}

	///<summary>An X-ray whose save failed outside a capture session (CaptureQuarantine.Keep): whose it is, and where it was going.</summary>
	public sealed class CaptureUnsaved {
		public long PatNum { get; set; }
		public string PatientName { get; set; }="";
		///<summary>0 for a single image.</summary>
		public long MountNum { get; set; }
		///<summary>The slot, or 0 when the mount had none left.</summary>
		public long MountItemNum { get; set; }
		public int SlotItemOrder { get; set; }
		public string ToothNumbers { get; set; }="";
		///<summary>The target in words, "Slot 3 (teeth 2,3)" or "Single image".</summary>
		public string Slot { get; set; }="";
		public long DocCategory { get; set; }
		public long ImagingDeviceNum { get; set; }
		///<summary>The TWAIN source.</summary>
		public string Source { get; set; }="";
		public string Reason { get; set; }="";
		///<summary>MA-ROUTE-IMAGES: CaptureSidecarKeys.CaptureKey, TakenByUserNum and Waiting.</summary>
		public Guid CaptureKey { get; set; }
		public long TakenByUserNum { get; set; }
		public bool IsWaiting { get; set; }
	}

	///<summary>The unassigned captures on this computer (design 7.12 "Visibility").</summary>
	public sealed class CaptureUnassignedInfo {
		///<summary>Image files under Capture\quarantine.</summary>
		public int Count { get; set; }
		///<summary>The last-write time of the oldest, or null.</summary>
		public DateTime? Oldest { get; set; }
		///<summary>The oldest is more than 30 days old: the line asks for recovery now.</summary>
		public bool IsOverdue { get; set; }
		///<summary>"N unassigned capture(s) on this computer." (with the warning when IsOverdue), or null when there are none.</summary>
		public string Text { get; set; }
	}
}
