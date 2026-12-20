// IMG-CAMBUTTON (docs/specs/imaging-camera-button.md; owner, 2026-12-20): what a plain click on the Imaging module's Camera button starts, a
// practice-wide setting in Setup > Imaging ("Camera button opens"): Quick photos (the default), the last session used (as before), or a particular
// photo mount layout. Kept in the program's own settings table (forksetting, key ImagingCameraButtonOpens), never in Open Dental's preference
// table; a missing row is the default. The decision itself is pure (CameraButtonDecision): no window, no database. C# 7.3 (the project's
// language version): no nullable annotations.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Photo {
	///<summary>The three choices of "Camera button opens", in the order Setup > Imaging lists them.</summary>
	public enum CameraButtonOpens {
		///<summary>Quick photos (the default, also when the setting has no row or cannot be read).</summary>
		QuickPhotos,
		///<summary>The kind of session started last on this computer since the program started (memory only), else the first photo mount layout,
		///else quick photos: the button's behaviour before the setting.</summary>
		LastSession,
		///<summary>A new photo mount of one layout (MountDefNum). A layout that was deleted or is no longer a photo layout starts quick photos.</summary>
		PhotoMount,
	}

	///<summary>The setting's value: the choice, and the layout's MountDefNum for PhotoMount (0 otherwise). Immutable.</summary>
	public sealed class CameraButtonChoice:IEquatable<CameraButtonChoice> {
		public CameraButtonOpens Opens { get; }
		public long MountDefNum { get; }

		public CameraButtonChoice(CameraButtonOpens opens,long mountDefNum=0) {
			Opens=opens;
			MountDefNum=opens==CameraButtonOpens.PhotoMount ? Math.Max(0,mountDefNum) : 0;
		}

		public static CameraButtonChoice Default {
			get {
				return new CameraButtonChoice(CameraButtonOpens.QuickPhotos);
			}
		}

		public bool Equals(CameraButtonChoice other) {
			return other!=null && other.Opens==Opens && other.MountDefNum==MountDefNum;
		}

		public override bool Equals(object obj) {
			return Equals(obj as CameraButtonChoice);
		}

		public override int GetHashCode() {
			return ((int)Opens*397)^MountDefNum.GetHashCode();
		}
	}

	///<summary>What a plain Camera click starts.</summary>
	public enum CameraButtonStartKind {
		///<summary>The selected photo mount of today, which has an empty photo slot, is continued (whatever the setting says).</summary>
		ContinueSelected,
		QuickPhotos,
		///<summary>A new photo mount of the layout MountDefNum.</summary>
		NewPhotoMount,
	}

	///<summary>The decision: what to start, the layout for NewPhotoMount, and whether the set layout was missing (quick photos instead).</summary>
	public sealed class CameraButtonStart {
		public CameraButtonStartKind Kind { get; }
		public long MountDefNum { get; }
		///<summary>True when the setting names a photo mount layout that is not a photo layout now (deleted, or its photo slots gone): quick photos
		///start instead, and the click writes a log line.</summary>
		public bool IsFallback { get; }

		public CameraButtonStart(CameraButtonStartKind kind,long mountDefNum=0,bool isFallback=false) {
			Kind=kind;
			MountDefNum=kind==CameraButtonStartKind.NewPhotoMount ? mountDefNum : 0;
			IsFallback=isFallback;
		}
	}

	///<summary>The Camera button's decision. Pure: given the setting, the kind of session last started and the photo mount layouts, which session
	///to start.</summary>
	public static class CameraButtonDecision {
		///<summary>mountDefNumLast: the session started last in this run of the program (a MountDefNum, 0 for quick photos, -1 for none yet).
		///listPhotoMountDefNums: the photo mount layouts (OdPhotoStore.GetPhotoMountDefs), in their order. isSelectedPhotoMountUnfinishedToday: the
		///module has a photo mount of today selected with an empty photo slot; it is continued, as before the setting.</summary>
		public static CameraButtonStart Decide(CameraButtonChoice choice,long mountDefNumLast,IReadOnlyList<long> listPhotoMountDefNums,
			bool isSelectedPhotoMountUnfinishedToday)
		{
			if(isSelectedPhotoMountUnfinishedToday) {
				return new CameraButtonStart(CameraButtonStartKind.ContinueSelected);
			}
			choice=choice??CameraButtonChoice.Default;
			IReadOnlyList<long> listMountDefNums=listPhotoMountDefNums??new List<long>();
			switch(choice.Opens) {
				case CameraButtonOpens.LastSession:
					//Exactly the button before the setting: quick photos when they were last; else the last layout, or the first one when it is gone or
					//none was started yet; else (no photo layout) quick photos.
					if(mountDefNumLast==0) {
						return new CameraButtonStart(CameraButtonStartKind.QuickPhotos);
					}
					long mountDefNum=listMountDefNums.Contains(mountDefNumLast) ? mountDefNumLast : listMountDefNums.FirstOrDefault();
					if(mountDefNum<=0) {
						return new CameraButtonStart(CameraButtonStartKind.QuickPhotos);
					}
					return new CameraButtonStart(CameraButtonStartKind.NewPhotoMount,mountDefNum);
				case CameraButtonOpens.PhotoMount:
					if(choice.MountDefNum>0 && listMountDefNums.Contains(choice.MountDefNum)) {
						return new CameraButtonStart(CameraButtonStartKind.NewPhotoMount,choice.MountDefNum);
					}
					return new CameraButtonStart(CameraButtonStartKind.QuickPhotos,isFallback:true);
				default:
					return new CameraButtonStart(CameraButtonStartKind.QuickPhotos);
			}
		}
	}

	///<summary>The setting in forksetting: its stored form (invariant), its read through the cache of the preferences' group, and its save, which
	///needs the Setup permission and makes one Setup security-log entry naming the old and new choice.</summary>
	public static class CameraButtonSetting {
		public const string KEY_NAME="ImagingCameraButtonOpens";
		public const string VALUE_QUICK_PHOTOS="QuickPhotos";
		public const string VALUE_LAST_SESSION="LastSession";
		///<summary>Followed by the layout's MountDefNum: "MountDef:12".</summary>
		public const string VALUE_MOUNT_PREFIX="MountDef:";

		///<summary>The stored value read as a choice. Missing, blank, unknown or a MountDef value without a positive number: the default, Quick photos.
		///</summary>
		public static CameraButtonChoice Parse(string value) {
			string text=(value??"").Trim();
			if(string.Equals(text,VALUE_LAST_SESSION,StringComparison.Ordinal)) {
				return new CameraButtonChoice(CameraButtonOpens.LastSession);
			}
			if(text.StartsWith(VALUE_MOUNT_PREFIX,StringComparison.Ordinal)
				&& long.TryParse(text.Substring(VALUE_MOUNT_PREFIX.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long mountDefNum)
				&& mountDefNum>0)
			{
				return new CameraButtonChoice(CameraButtonOpens.PhotoMount,mountDefNum);
			}
			return CameraButtonChoice.Default;
		}

		///<summary>The stored value of a choice (invariant). A PhotoMount choice without a layout is stored as Quick photos.</summary>
		public static string Format(CameraButtonChoice choice) {
			switch(choice.Opens) {
				case CameraButtonOpens.LastSession:
					return VALUE_LAST_SESSION;
				case CameraButtonOpens.PhotoMount when choice.MountDefNum>0:
					return VALUE_MOUNT_PREFIX+choice.MountDefNum.ToString(CultureInfo.InvariantCulture);
				default:
					return VALUE_QUICK_PHOTOS;
			}
		}

		///<summary>The choice as the security log names it: "Quick photos", "The last session used", "the photo mount layout "Intraoral 5"
		///(MountDefNum 12)". funcLayoutName gives a layout's name, or null when it is not known.</summary>
		public static string GetLogName(CameraButtonChoice choice,Func<long,string> funcLayoutName) {
			switch(choice.Opens) {
				case CameraButtonOpens.LastSession:
					return "The last session used";
				case CameraButtonOpens.PhotoMount when choice.MountDefNum>0:
					string name=funcLayoutName?.Invoke(choice.MountDefNum);
					string number="MountDefNum "+choice.MountDefNum.ToString(CultureInfo.InvariantCulture);
					return string.IsNullOrWhiteSpace(name) ? "the photo mount layout "+number : "the photo mount layout \""+name.Trim()+"\" ("+number+")";
				default:
					return "Quick photos";
			}
		}

		///<summary>The security-log text of a change: "Camera button opens changed from Quick photos to The last session used".</summary>
		public static string GetLogText(CameraButtonChoice choiceOld,CameraButtonChoice choiceNew,Func<long,string> funcLayoutName) {
			return "Camera button opens changed from "+GetLogName(choiceOld,funcLayoutName)+" to "+GetLogName(choiceNew,funcLayoutName);
		}

		///<summary>The current choice, from the cache (a missing row: Quick photos). Never throws: the Camera click reads it.</summary>
		public static CameraButtonChoice Get() {
			try {
				return Parse(ForkSettings.GetCachedOrDefault(KEY_NAME,null));
			}
			catch(Exception ex) {
				ODException.SwallowAnyException(() => Logger.WriteLine("IMG-CAMBUTTON: the Camera button setting was not read ("+ex.GetType().Name
					+"); Quick photos.","Imaging"));
				return CameraButtonChoice.Default;
			}
		}

		///<summary>Saves choiceNew when its stored form differs from choiceOld's. Needs the Setup permission (ForkSettings.Save checks it and throws
		///an ApplicationException otherwise, changing nothing). One Setup security-log entry (GetLogText, then the stored values), the cache and the
		///signal to the other workstations come from ForkSettings.Save. True when a row changed.</summary>
		public static bool Save(CameraButtonChoice choiceOld,CameraButtonChoice choiceNew,Func<long,string> funcLayoutName) {
			if(Format(choiceOld)==Format(choiceNew)) {
				return false;//unchanged (a missing row stays missing: it reads as Quick photos)
			}
			List<ForkSetting> listSettings=new List<ForkSetting> { new ForkSetting { SettingKey=KEY_NAME,SettingValue=Format(choiceNew) } };
			return ForkSettings.Save(listSettings,EnumPermType.Setup,GetLogText(choiceOld,choiceNew,funcLayoutName)).Count>0;
		}
	}
}
