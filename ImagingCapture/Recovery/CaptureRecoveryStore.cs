// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using ImagingCapture.Save;
using ImagingCapture.Settings;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace ImagingCapture.Recovery {
	///<summary>The database reads and writes of the quarantine window and Recover recent captures apart from saving an image (RadiographImport
	///has its own seam, IRadiographStore), as a thin seam so that the filing rules can be tested without a database. OdCaptureRecoveryStore is
	///the real one; every member is one OpenPmsDentalBusiness call. UI thread only.</summary>
	public interface ICaptureRecoveryStore {
		///<summary>Security.IsAuthorized(permType,date) with no message box: false with message (the refusal, translated) when the user lacks
		///the permission or the date is before its lock date. DateTime.MinValue checks no date.</summary>
		bool IsAuthorized(EnumPermType permType,DateTime date,out string message);
		///<summary>Patients.GetPat, or null when there is no such patient.</summary>
		Patient GetPatient(long patNum);
		///<summary>The patient patNum was merged into (Merge Patients, done by the OpenPMS API, archives the patient merged from and moves its mounts and
		///documents), following later merges of that patient, or 0 when patNum is not a merged patient (PatientLinks.WasPatientMerged).</summary>
		long GetMergedIntoPatNum(long patNum);
		///<summary>Mounts.GetByNum, or null when there is no such mount.</summary>
		Mount GetMount(long mountNum);
		///<summary>MountItems.GetItemsForMount: ordered by ItemOrder.</summary>
		List<MountItem> GetMountItems(long mountNum);
		///<summary>Documents.GetDocumentsForMountItems: parallel to listMountItems, null for an empty item.</summary>
		List<Document> GetDocumentsForMountItems(List<MountItem> listMountItems);
		///<summary>Documents.GetAllWithPat: every document of the patient.</summary>
		List<Document> GetPatientDocuments(long patNum);
		///<summary>The ImageCreate security-log entries of the patient with FKey in listDocNums (the capture entries of design 7.9 and of a
		///recovery).</summary>
		List<SecurityLog> GetImageCreateLogEntries(long patNum,List<long> listDocNums);
		///<summary>Defs.GetDef(DefCat.ImageCats,defNum) is not null and not hidden.</summary>
		bool IsCategoryValid(long defNum);
		///<summary>The image categories that are not hidden, in their order (Defs.GetDefsForCategory(DefCat.ImageCats,true)).</summary>
		List<Def> GetImageCategories();
		///<summary>RadiographProvider.GetDefaultProvNumFromDb (design 10.8).</summary>
		long GetDefaultProvNum(Patient patient);
		///<summary>The imagingdevice row, or null.</summary>
		ImagingDevice GetImagingDevice(long imagingDeviceNum);
		///<summary>The Setup security-log entries with FKey=imagingDeviceNum (Test capture's verification records, design 9.3).</summary>
		List<SecurityLog> GetSetupLogEntries(long imagingDeviceNum);
		///<summary>SecurityLogs.MakeLogEntry(permType,patNum,logText,fKey,DateTime.MinValue). Throws on failure.</summary>
		void MakeLogEntry(EnumPermType permType,long patNum,string logText,long fKey);
		///<summary>The Open Dental user name of the current user, for the sidecar's disposition.</summary>
		string GetUserName();
	}

	///<summary>READS-IMAGES: a store that can say itself which captures are filed already (findCaptures), without the patient's documents and their lines in the security log.</summary>
	public interface ICaptureFinder {
		bool IsFinding { get; }
		///<summary>Those of the captures that this patient has a document of: the document's number, and "captureId" or "time" (CaptureJournalMatch). Throws when it cannot be told.</summary>
		Dictionary<CaptureFileEntry,(long docNum,string how)> FindFiled(IReadOnlyList<CaptureFileEntry> listEntries,long patNum);
	}

	///<summary>ICaptureRecoveryStore through OpenPmsDentalBusiness. Not exercised by the unit tests, which have no database.</summary>
	public sealed class OdCaptureRecoveryStore:ICaptureRecoveryStore,ICaptureFinder {
		///<summary>The most captures that one question may name.</summary>
		private const int CAPTURES_MAX=500;

		public bool IsFinding => ImageFiles.IsOn;

		public Dictionary<CaptureFileEntry,(long docNum,string how)> FindFiled(IReadOnlyList<CaptureFileEntry> listEntries,long patNum) {
			Dictionary<CaptureFileEntry,(long docNum,string how)> dictFiled=new Dictionary<CaptureFileEntry,(long docNum,string how)>();
			for(int i=0;i<listEntries.Count;i+=CAPTURES_MAX) {
				List<CaptureFileEntry> listAsked=listEntries.Skip(i).Take(CAPTURES_MAX).ToList();
				CapturesFound capturesFound=SetupListCalls.Send<CapturesFound>(new ApiCall(ApiOperations.FindCaptures) { Body=new FindCapturesRequest { Items=listAsked.Select(x => {
					DateTime dateTimeExpected=CaptureJournalMatch.GetExpectedDateCreated(x);
					return new FindCapturesRequestItemsItem { CaptureKey=CaptureKeys.Of(x).ToString("D"),PatNum=patNum,CaptureId=string.IsNullOrEmpty(x.CaptureId) ? null : x.CaptureId,
						DateCreated=dateTimeExpected.Year<1880 ? null : PracticeClock.ToApi(dateTimeExpected) };
				}).ToList() } }).Value;
				if(capturesFound.Items.Count!=listAsked.Count) {//one for each, in the same order
					throw OpenPmsDentalBusiness.Api.Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.FindCaptures.OperationId,"Items");
				}
				for(int j=0;j<listAsked.Count;j++) {
					CapturesFoundItemsItem item=capturesFound.Items[j];
					if(item.State=="Filed" && item.PatNum==patNum && item.DocNum>0) {
						dictFiled[listAsked[j]]=(item.DocNum.Value,item.FoundBy=="DateCreated" ? "time" : "captureId");
					}
				}
			}
			return dictFiled;
		}

		public bool IsAuthorized(EnumPermType permType,DateTime date,out string message) {
			string messageRefused="";
			bool isAuthorized=Security.IsAuthorized(permType,date,actionNotAuthorized:text => messageRefused=text);
			message=isAuthorized ? "" : (messageRefused??"").Trim();
			if(!isAuthorized && message=="") {
				message="Not authorized for "+GroupPermissions.GetDesc(permType)+".";
			}
			return isAuthorized;
		}

		public Patient GetPatient(long patNum) {
			return patNum<=0 ? null : Patients.GetPat(patNum);
		}

		public long GetMergedIntoPatNum(long patNum) {
			if(ImagesCalls.IsOn()) {
				throw new InvalidOperationException("The OpenPMS API says it when the image is filed (fileCapture, patient_merged).");
			}
			return PatientLinks.GetPatNumMergedInto(patNum);
		}

		public Mount GetMount(long mountNum) {
			if(mountNum<=0) {
				return null;
			}
			Mount mount=Mounts.GetByNum(mountNum);
			return mount==null || mount.MountNum==0 ? null : mount;//GetByNum gives a new Mount when there is none
		}

		public List<MountItem> GetMountItems(long mountNum) {
			return MountItems.GetItemsForMount(mountNum);
		}

		public List<Document> GetDocumentsForMountItems(List<MountItem> listMountItems) {
			return Documents.GetDocumentsForMountItems(listMountItems).ToList();
		}

		public List<Document> GetPatientDocuments(long patNum) {
			if(IsFinding) {
				throw new InvalidOperationException("The OpenPMS API is asked for the captures themselves (FindFiled).");
			}
			return Documents.GetAllWithPat(patNum).ToList();
		}

		public List<SecurityLog> GetImageCreateLogEntries(long patNum,List<long> listDocNums) {
			if(IsFinding) {
				throw new InvalidOperationException("The OpenPMS API is asked for the captures themselves (FindFiled).");
			}
			if(listDocNums==null || listDocNums.Count==0) {
				return new List<SecurityLog>();
			}
			return SecurityLogs.Refresh(patNum,new List<EnumPermType> { EnumPermType.ImageCreate },listDocNums).ToList();
		}

		public bool IsCategoryValid(long defNum) {
			Def def=Defs.GetDef(DefCat.ImageCats,defNum);
			return def!=null && !def.IsHidden;
		}

		public List<Def> GetImageCategories() {
			return Defs.GetDefsForCategory(DefCat.ImageCats,isShort:true);
		}

		public long GetDefaultProvNum(Patient patient) {
			return RadiographProvider.GetDefaultProvNumFromDb(patient);
		}

		public ImagingDevice GetImagingDevice(long imagingDeviceNum) {
			return ImagingDevices.GetDeepCopy().FirstOrDefault(x => x.ImagingDeviceNum==imagingDeviceNum);
		}

		public List<SecurityLog> GetSetupLogEntries(long imagingDeviceNum) {
			return ImagingCapture.Settings.CaptureChecksRouted.GetSetupLogEntries(imagingDeviceNum);
		}

		public void MakeLogEntry(EnumPermType permType,long patNum,string logText,long fKey) {
			SecurityLogs.MakeLogEntry(permType,patNum,logText,fKey,DateTime.MinValue);
		}

		public string GetUserName() {
			return Security.CurUser?.UserName??"";
		}
	}

	///<summary>The quarantine window's connections to the rest of the program, so that its rules can be tested with stand-ins. CreateDefault gives
	///the real ones.</summary>
	public sealed class CaptureRecoveryServices {
		public ICaptureRecoveryStore Store { get; set; }
		public IRadiographStore RadiographStore { get; set; }
		public ICaptureFileStore FileStore { get; set; }
		public Func<DateTime> FuncNow { get; set; }
		///<summary>capture.ini (LocalCaptureConfig.Load), for the 16-bit conditions of a 16-bit capture (design 7.8).</summary>
		public Func<LocalCaptureConfig> FuncLoadConfig { get; set; }
		///<summary>This computer (ODEnvironment.MachineName).</summary>
		public Func<string> FuncGetComputerName { get; set; }
		///<summary>A line for Capture\capture-log.txt (CaptureLogFile.Write).</summary>
		public Action<string> ActionWriteLog { get; set; }
		///<summary>DEVSET: the device's shared capture settings in the database (OdDeviceSettingsStore). Null: none, every device counts as not
		///stored.</summary>
		public IDeviceSettingsStore DeviceSettingsStore { get; set; }

		public static CaptureRecoveryServices CreateDefault() {
			return new CaptureRecoveryServices {
				Store=new OdCaptureRecoveryStore(),
				RadiographStore=new OdRadiographStore(),
				FileStore=CaptureFileStore.CreateDefault(),
				FuncNow=() => DateTime.Now,
				FuncLoadConfig=() => LocalCaptureConfig.Load(),
				FuncGetComputerName=() => ODEnvironment.MachineName,
				ActionWriteLog=text => CaptureLogFile.Write(text),
				DeviceSettingsStore=new OdDeviceSettingsStore(),
			};
		}
	}
}
