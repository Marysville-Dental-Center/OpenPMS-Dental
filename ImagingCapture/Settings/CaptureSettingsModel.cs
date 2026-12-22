// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Settings {
	///<summary>The imaging device the Capture settings screen is for: the fields of its saved ImagingDevice row that it needs.</summary>
	public sealed class CaptureSettingsDevice {
		public long ImagingDeviceNum { get; set; }
		public string Description { get; set; }="";
		public string TwainName { get; set; }="";
	}

	///<summary>DEVSET: whether a row of the Capture settings screen can be shared through the database.</summary>
	public enum CaptureSettingShareKind {
		///<summary>Always this computer's (capture.ini).</summary>
		None,
		///<summary>Bits, ByteOrder16 and Polarity: shared by every computer once the device is stored (owner decision 2026-11-26).</summary>
		Fixed,
		///<summary>A sensor driver setting (`Source.*`): shared or per computer by the row's "Shared" tick.</summary>
		Tick,
	}

	///<summary>One key of the Capture settings screen: its value in the file, the value being edited, and what is wrong with it.</summary>
	public sealed class CaptureSettingRow {
		internal CaptureSettingRow(CaptureSettingDef settingDef,long imagingDeviceNum) {
			Def=settingDef;
			SectionName=settingDef.GetSectionName(imagingDeviceNum);
			DisplayName=settingDef.GetDisplayName(imagingDeviceNum);
		}

		public CaptureSettingDef Def { get; }
		///<summary>"Device.12".</summary>
		public string SectionName { get; }
		///<summary>"[Device.12] Bits".</summary>
		public string DisplayName { get; }
		///<summary>The key has a value where it is read from (the file, possibly empty; or the database for a shared key of a stored device).</summary>
		public bool IsPresent { get; internal set; }
		///<summary>The value as loaded, trimmed: from the file, or (DEVSET) from the database for a shared key of a stored device (IsFromDatabase);
		///"" when missing.</summary>
		public string BaselineText { get; internal set; }="";
		///<summary>The value being edited, trimmed.</summary>
		public string Text { get; internal set; }="";
		///<summary>Why Text is not valid, or "".</summary>
		public string Problem { get; internal set; }="";
		///<summary>A gated key: its value when it was last saved (in this computer's capture.ini, or for a shared key of a stored device, in the
		///database by any computer), or null (never saved, or not gated).</summary>
		public string SavedText { get; internal set; }
		///<summary>A gated key whose value differs from SavedText: changed outside Open Dental.</summary>
		public bool IsChangedOutside { get; internal set; }
		///<summary>DEVSET: whether the row can be shared.</summary>
		public CaptureSettingShareKind ShareKind { get; internal set; }
		///<summary>DEVSET: the row is (or a save makes it) the device's, for every computer: always for Fixed once the device is stored, the tick for
		///Tick. A Fixed row of a device that is not stored yet is true too: the save moves it.</summary>
		public bool IsShared { get; internal set; }
		///<summary>IsShared as loaded.</summary>
		public bool IsSharedBaseline { get; internal set; }
		///<summary>DEVSET: why a Tick row started unticked (DeviceSettingsKeys.TextHardwareReason), or "".</summary>
		public string SharedReason { get; internal set; }="";
		///<summary>DEVSET: BaselineText came from the database (a shared key of a stored device).</summary>
		public bool IsFromDatabase { get; internal set; }
		///<summary>The value in this computer's capture.ini when loaded, trimmed ("" when missing).</summary>
		public string FileText { get; internal set; }="";

		public bool IsChanged => Text!=BaselineText || IsShared!=IsSharedBaseline;
	}

	///<summary>What a Save did.</summary>
	public sealed class CaptureSettingsSaveResult {
		///<summary>capture.ini was written (or needed no write) and reads back as edited.</summary>
		public bool IsSaved { get; set; }
		///<summary>The Setup security-log entry with the new hash was written for the device. Without it, the hash check counts the new values as
		///changed outside Open Dental.</summary>
		public bool IsLogged { get; set; }
		///<summary>Why nothing was saved or logged, one or two sentences, or "".</summary>
		public string Error { get; set; }="";
		///<summary>capture.ini changed on disk since the screen loaded it, so nothing was saved: the screen must load it again first.</summary>
		public bool IsFileChangedSinceLoad { get; set; }
		///<summary>DEVSET: another computer changed the device's shared settings in the database since the screen loaded them (or is saving them
		///now), so nothing was saved: reopen Capture settings.</summary>
		public bool IsDeviceChangedSinceLoad { get; set; }
		///<summary>DEVSET: the device's shared settings were written to the database, with their entry (DeviceEntry).</summary>
		public bool IsDeviceSaved { get; set; }
		public DeviceSettingsLogEntry DeviceEntry { get; set; }
		///<summary>Problems that did not stop the save: the file had to go to the fallback path, a shared entry could not be logged, and the like.</summary>
		public List<string> ListWarnings { get; set; }=new List<string>();
		///<summary>The entry written for the device, or null.</summary>
		public CaptureSettingsLogEntry Entry { get; set; }
		///<summary>Entries written for other devices whose verified hash the shared [Session] and [Twain] keys changed.</summary>
		public List<CaptureSettingsLogEntry> ListEntriesShared { get; set; }=new List<CaptureSettingsLogEntry>();
	}

	///<summary>The state and logic of the Capture settings screen (design 9.3, 10.7), so the window stays thin and this can be tested with temporary
	///files and a fake store. It edits capture.ini of this computer through LocalCaptureConfig for one imaging device: [Session], [Twain], the
	///device's [Device.N], [Keys] and [Sounds] (CaptureSettingsCatalog; the camera sections stay with FormVideo's settings and Learn). Every value
	///is checked with the parsers the program reads it with (CaptureSettingsValidator); nothing is saved while one is invalid.
	///
	///Save (Setup permission) writes only the values that were edited, so other lines, comments and keys stay as they are, then reads the file
	///back, and writes a Setup security-log entry (PatNum 0, FKey=ImagingDeviceNum) with every changed key's old and new value, the gated values
	///and the new GatedSettingsHash for the device (CaptureSettingsLogEntry): that entry is what the hash check of the capture session, Test
	///capture and the 16-bit decision compares the file with (CaptureSettingsCheck). A save without edits is logged too: it accepts the values in
	///the file, which is how settings that were never saved, or changed outside Open Dental, become verified once a Setup user reviewed them.
	///
	///So that a value changed outside Open Dental is never accepted unseen, Save refuses when the file changed on disk since it was loaded (the
	///screen loads it again), and logs nothing when the file does not read back as edited. [Session] and [Twain] are in every device's hash: when
	///a save changes them, each other device whose settings were verified before gets an entry with its new hash too, so the change made here does
	///not count as a change outside Open Dental for it.
	///
	///DEVSET (docs/specs/sensor-settings-per-device.md, "Saving and moving"): the device's Bits, ByteOrder16 and Polarity and every sensor driver
	///setting whose "Shared" tick is on belong to the device, not to this computer. Once the device is stored, their rows show the database's
	///values; a save writes them to the database first (IDeviceSettingsStore, under the device's lock, with a DeviceSettingsLogEntry), then
	///removes them from this computer's capture.ini and writes the per-computer values there. Unticking a key moves its value into this
	///computer's file, ticking it moves this computer's value into the database. A device that is not stored yet moves with its first save. All
	///members are called on the UI thread.</summary>
	public sealed class CaptureSettingsModel {
		public const string TextMove="These settings are kept on this computer only. Saving moves the ones marked Shared to the database, for every "
			+"computer.";
		public const string TextLeftovers="capture.ini on this computer still has driver settings for this device, which are no longer used; Save "
			+"removes them.";
		public const string TextSourceSettingsUnused="The device's shared driver settings are not used on this computer: its capture.ini has no "
			+"SettingsCap (a driver before twain-contract 1.4).";
		public const string TextStored="Bits, ByteOrder16, Polarity, the display image keys and the driver settings marked Shared are saved in the "
			+"database for every computer; the others are this computer's.";
		public const string TextNewTicks="Some driver settings on this computer have no Shared tick saved yet; saving moves the ones marked Shared "
			+"to the database.";

		private readonly CaptureSettingsServices _services;
		private List<CaptureSettingRow> _listRows=new List<CaptureSettingRow>();

		public CaptureSettingsModel(CaptureSettingsDevice device,CaptureSettingsServices services) {
			Device=device??throw new ArgumentNullException(nameof(device));
			_services=services??throw new ArgumentNullException(nameof(services));
			if(device.ImagingDeviceNum<=0) {
				throw new ArgumentException("The device must be saved first (ImagingDeviceNum above 0).",nameof(device));
			}
			ComputerName=(_services.FuncGetComputerName?.Invoke()??"").Trim();
		}

		#region Properties
		public CaptureSettingsDevice Device { get; }
		public string ComputerName { get; }
		public IReadOnlyList<CaptureSettingRow> ListRows => _listRows;
		///<summary>The hash check of the file as loaded (design 9.3).</summary>
		public CaptureSettingsCheck SettingsCheck { get; private set; }
		///<summary>DEVSET: the device's shared settings in the database as loaded, and their check against the latest entry.</summary>
		public DeviceSettingsView DeviceView { get; private set; }
		///<summary>The file the values were read from (or the one a save will create), and why it could not be read, if so.</summary>
		public string FileText { get; private set; }="";
		///<summary>Changes whenever something the window shows changed.</summary>
		public int Version { get; private set; }

		public bool HasChanges => _listRows.Any(x => x.IsChanged);
		public int CountChanges => _listRows.Count(x => x.IsChanged);
		public bool HasProblems => _listRows.Any(x => x.Problem!="");
		///<summary>DEVSET: the device's shared settings are in the database.</summary>
		public bool IsDeviceStored => DeviceView!=null && DeviceView.IsStored;
		#endregion Properties

		///<summary>Why the driver's saved description of its settings gave no Source.* rows, or "" (IMG-SRCSET).</summary>
		public string SourceSettingsSchemaError { get; private set; }="";

		///<summary>FB-1, IMG-CAPLABEL: the names of the numbers in capability, code list and display item rows, from the sensor driver (saved beside
		///capture.ini) and capture.ini [CapabilityNames], read by Load. Never null.</summary>
		public CaptureCapabilityNames CapabilityNames { get; private set; }=new CaptureCapabilityNames();

		#region Methods - editing
		///<summary>Reads capture.ini, the device's shared settings in the database and the hash checks again; edits are discarded.</summary>
		public void Load() {
			LocalCaptureConfig config=LoadConfig();
			long imagingDeviceNum=Device.ImagingDeviceNum;
			List<SecurityLog> listSetupLogs=null;
			string errorSetupLogs="the security log could not be read";
			try {
				listSetupLogs=_services.Store.GetSetupLogEntries(imagingDeviceNum)?.ToList();
			}
			catch(Exception ex) {
				errorSetupLogs+=": "+ex.Message;
			}
			DeviceView=DeviceSettingsView.Load(config,imagingDeviceNum,_services.DeviceSettingsStore,listSetupLogs);
			DeviceSettingsState state=DeviceView.State;
			//The database's keys are rows even where this computer's file and the driver's description do not have them.
			List<string> listExtraLabels=state.DictValues.Keys.Where(x => DeviceSettingsKeys.IsShareableSourceKey(x)).Concat(state.ListPerComputerKeys)
				.Select(x => CaptureSettingsCatalog.SectionDevice+"."+x).ToList();
			_listRows=new List<CaptureSettingRow>();
			string schemaError;
			List<CaptureSettingDef> listDefs=CaptureSettingsCatalog.GetSettings(imagingDeviceNum,config,listExtraLabels,out schemaError);
			SourceSettingsSchemaError=schemaError;
			string errorSchemaNames;
			CapabilityNames=CaptureCapabilityNames.Read(config,imagingDeviceNum,SourceSettingsSchema.LoadForDevice(config,imagingDeviceNum,out errorSchemaNames));
			foreach(CaptureSettingDef settingDef in listDefs) {
				CaptureSettingRow row=new CaptureSettingRow(settingDef,imagingDeviceNum);
				row.FileText=GetValue(config,row);
				row.IsPresent=config.ContainsKey(row.SectionName,settingDef.Key);
				row.BaselineText=row.FileText;
				LoadShare(row,state);
				row.Text=row.BaselineText;
				row.IsSharedBaseline=row.IsShared;
				_listRows.Add(row);
			}
			string path=config.PathLoaded??config.PathPrimary??"";
			FileText="capture.ini: "+(path=="" ? "(no path)" : path)+(config.PathLoaded==null ? " (not created yet: every value is its default)." : ".");
			if(!string.IsNullOrWhiteSpace(config.LastError)) {
				FileText+=" "+config.LastError.Trim();
			}
			SettingsCheck=listSetupLogs==null ? CaptureSettingsCheck.Unknown(imagingDeviceNum,ComputerName,errorSetupLogs)
				: CaptureSettingsCheck.Check(config,imagingDeviceNum,ComputerName,listSetupLogs);
			foreach(CaptureSettingRow row in _listRows.Where(x => x.Def.IsGated)) {
				if(row.IsFromDatabase || (row.ShareKind==CaptureSettingShareKind.Fixed && IsDeviceStored)) {
					//DEVSET: a shared key of a stored device is checked against the device's latest entry, made on any computer.
					row.SavedText=DeviceView.LastSaved?.GetValue(row.Def.Key);
					row.IsChangedOutside=DeviceView.Status==DeviceSettingsStatus.ChangedOutside
						&& DeviceView.ListChangedKeys.Contains(row.Def.Key,StringComparer.OrdinalIgnoreCase);
					continue;
				}
				row.SavedText=SettingsCheck.LastSaved?.GetGatedValue(row.Def.Label);
				//Also a Bits or Allow16Bit left empty by a save logged before their defaults changed on 2026-11-01 (8 to 16, 0 to 1), which the file
				//still leaves empty: the check lists it, so it is never accepted unseen.
				row.IsChangedOutside=(row.SavedText!=null
					&& GatedSettingsHash.NormalizeValue(row.Def.Key,row.SavedText)!=GatedSettingsHash.NormalizeValue(row.Def.Key,row.BaselineText))
					|| SettingsCheck.ListChangedLabels.Contains(row.Def.Label,StringComparer.OrdinalIgnoreCase);
			}
			Validate();
			Version++;
		}

		///<summary>DEVSET: the row's share kind, its first tick and, for a shared key of a stored device, its value from the database.</summary>
		private void LoadShare(CaptureSettingRow row,DeviceSettingsState state) {
			if(row.Def.Section!=CaptureSettingsCatalog.SectionDevice) {
				return;
			}
			bool isStored=state.IsStored;
			if(DeviceSettingsKeys.IsFixedKey(row.Def.Key)) {
				row.ShareKind=CaptureSettingShareKind.Fixed;
				row.IsShared=true;
				if(isStored) {
					row.IsFromDatabase=true;
					row.IsPresent=state.HasValue(row.Def.Key);
					row.BaselineText=state.GetValue(row.Def.Key);
				}
				return;
			}
			if(!DeviceSettingsKeys.IsShareableSourceKey(row.Def.Key)) {
				return;
			}
			row.ShareKind=CaptureSettingShareKind.Tick;
			if(isStored && state.IsPerComputer(row.Def.Key)) {
				row.IsShared=false;
				return;
			}
			if(isStored && state.HasValue(row.Def.Key)) {
				row.IsShared=true;
				row.IsFromDatabase=true;
				row.IsPresent=true;
				row.BaselineText=state.GetValue(row.Def.Key);
				return;
			}
			//No tick saved yet: the first state by the rule (hardware identifiers start per computer), with this computer's value.
			string reason;
			row.IsShared=DeviceSettingsKeys.IsSharedByDefault(row.Def.Key,row.FileText,out reason);
			row.SharedReason=reason;
		}

		///<summary>Sets the value being edited of ListRows[idx] (trimmed) and checks every value again. False for an index out of range.</summary>
		public bool SetText(int idx,string text) {
			if(idx<0 || idx>=_listRows.Count) {
				return false;
			}
			string textTrimmed=(text??"").Trim();
			if(_listRows[idx].Text==textTrimmed) {
				return true;
			}
			_listRows[idx].Text=textTrimmed;
			Validate();
			Version++;
			return true;
		}

		///<summary>DEVSET: sets the "Shared" tick of ListRows[idx], a sensor driver setting (ShareKind Tick). The value being edited stays: Save moves it
		///into the database (ticked) or into this computer's capture.ini (unticked). False for another row or an index out of range.</summary>
		public bool SetShared(int idx,bool isShared) {
			if(idx<0 || idx>=_listRows.Count || _listRows[idx].ShareKind!=CaptureSettingShareKind.Tick) {
				return false;
			}
			if(_listRows[idx].IsShared==isShared) {
				return true;
			}
			_listRows[idx].IsShared=isShared;
			Validate();
			Version++;
			return true;
		}

		///<summary>Every value and tick back to the ones as loaded.</summary>
		public void UndoChanges() {
			foreach(CaptureSettingRow row in _listRows) {
				row.Text=row.BaselineText;
				row.IsShared=row.IsSharedBaseline;
			}
			Validate();
			Version++;
		}

		///<summary>The index of the row for section ("Device" for the device's section) and key, or -1.</summary>
		public int IndexOf(string section,string key) {
			return _listRows.FindIndex(x => string.Equals(x.Def.Section,section,StringComparison.OrdinalIgnoreCase)
				&& string.Equals(x.Def.Key,key,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>The problems, one line each: "[Device.12] Bits=12 is not one of 16, 14, 8."</summary>
		public List<string> GetProblemTexts() {
			return _listRows.Where(x => x.Problem!="").Select(x => x.Problem).ToList();
		}

		///<summary>The edits of values, as the security-log entries will list them, for the confirmation before Save.</summary>
		public List<CaptureSettingChange> GetPendingChanges() {
			return _listRows.Where(x => x.Text!=x.BaselineText).Select(x => ToChange(x,x.BaselineText,x.Text)).ToList();
		}

		///<summary>DEVSET: what a Save moves between this computer's capture.ini and the database, one line each, for the confirmation before Save:
		///ticks changed, the values a first save moves, and the leftovers it removes.</summary>
		public List<string> GetPendingMoveTexts() {
			List<string> listTexts=new List<string>();
			if(_services.DeviceSettingsStore==null) {
				return listTexts;
			}
			foreach(CaptureSettingRow row in _listRows.Where(x => x.ShareKind!=CaptureSettingShareKind.None)) {
				if(row.IsShared!=row.IsSharedBaseline) {
					listTexts.Add(row.DisplayName+": "+(row.IsShared ? "this computer -> shared by every computer (database)"
						: "shared by every computer -> this computer only (capture.ini)"));
				}
				else if(row.IsShared && !row.IsFromDatabase && row.FileText!="") {
					listTexts.Add(row.DisplayName+"="+row.FileText+": capture.ini -> the database, for every computer");
				}
				else if(row.IsShared && row.IsFromDatabase && row.FileText!="") {
					listTexts.Add(row.DisplayName+": the value still in capture.ini ("+row.FileText+") is removed; the database's is used");
				}
			}
			return listTexts;
		}

		///<summary>DEVSET: what the screen says about the device's shared settings, or "": not valid or changed outside (the session does not open the
		///source until a save repairs it), the move of a device not stored yet, leftovers in this computer's file, a computer without SettingsCap,
		///and keys without a saved tick.</summary>
		public string GetDeviceNoticeText() {
			if(DeviceView==null || _services.DeviceSettingsStore==null) {
				return "";
			}
			//At most three lines: what must be fixed first, then what a save does; TextStored only when there is nothing else to say.
			List<string> listTexts=new List<string>();
			bool hasMove=_listRows.Any(x => x.ShareKind!=CaptureSettingShareKind.None && x.IsSharedBaseline && !x.IsFromDatabase && x.FileText!=""
				&& !(IsDeviceStored && x.ShareKind==CaptureSettingShareKind.Fixed));
			if(!DeviceView.IsUsable) {
				listTexts.Add(DeviceView.Text+" "+(DeviceView.Status==DeviceSettingsStatus.ChangedOutside ? DeviceView.TextRepair : "Saving repairs it."));
				if(IsDeviceStored && DeviceView.ListLeftoverKeys.Count>0) {
					listTexts.Add(TextLeftovers);
				}
				return string.Join(" ",listTexts);
			}
			if(!IsDeviceStored) {
				return hasMove ? TextMove : "";
			}
			if(DeviceView.ListLeftoverKeys.Count>0) {
				listTexts.Add(TextLeftovers);
			}
			if(hasMove) {
				listTexts.Add(TextNewTicks);
			}
			if(DeviceView.IsSourceSettingsUnused) {
				listTexts.Add(TextSourceSettingsUnused);
			}
			if(listTexts.Count==0) {
				listTexts.Add(TextStored);
			}
			return string.Join(" ",listTexts);
		}

		#region IMG-DISP-2: the display image
		public const string TextDisplayOff="Off: X-rays are stored as 16-bit DICOM in their slot.";
		public const string TextDisplayOnFormat="16-bit originals are kept in {0}; staff work with the sensor software's display image.";
		public const string TextDisplayNeedsTest="Turning the display image on or changing it changes the device's settings hash: X-rays are taken at 8 bits "
			+"until Test capture runs once, on any computer.";
		public const string TextNewCategoryDefault="X-ray originals";

		///<summary>The DisplayItem and RawCategory rows, or null when the screen has none.</summary>
		public CaptureSettingRow RowDisplayItem => _listRows.FirstOrDefault(x => x.Def.Section==CaptureSettingsCatalog.SectionDevice
			&& x.Def.Key.Equals(DeviceSettingsKeys.KeyDisplayItem,StringComparison.OrdinalIgnoreCase));
		public CaptureSettingRow RowRawCategory => _listRows.FirstOrDefault(x => x.Def.Section==CaptureSettingsCatalog.SectionDevice
			&& x.Def.Key.Equals(DeviceSettingsKeys.KeyRawCategory,StringComparison.OrdinalIgnoreCase));

		///<summary>Design 4.1: the one line under the rows: on (both keys set and the category exists) or off, as the values being edited say.</summary>
		public string GetDisplayImageText() {
			CaptureSettingRow rowItem=RowDisplayItem;
			CaptureSettingRow rowCategory=RowRawCategory;
			if(rowItem==null || rowCategory==null || rowItem.Text=="" || rowItem.Problem!="" || rowCategory.Text=="" || rowCategory.Problem!="") {
				return TextDisplayOff;
			}
			ImagingCapture.UI.ImageCategoryItem item=_services.CategoryRule?.Find(DeviceSettingsState.ParseRawCategory(rowCategory.Text));
			return item==null ? TextDisplayOff : string.Format(CultureInfo.InvariantCulture,TextDisplayOnFormat,"\""+item.Name+"\"");
		}

		///<summary>The categories the RawCategory picker offers: those not hidden, plus the current one if it is hidden (ImageCategoryRule.GetPickList).</summary>
		public List<ImagingCapture.UI.ImageCategoryItem> GetRawCategoryChoices() {
			if(_services.CategoryRule==null) {
				return new List<ImagingCapture.UI.ImageCategoryItem>();
			}
			CaptureSettingRow row=RowRawCategory;
			return _services.CategoryRule.GetPickList(row==null ? 0 : DeviceSettingsState.ParseRawCategory(row.Text));
		}

		///<summary>The category's name for a RawCategory value, "" when unknown.</summary>
		public string GetCategoryName(string text) {
			ImagingCapture.UI.ImageCategoryItem item=_services.CategoryRule?.Find(DeviceSettingsState.ParseRawCategory(text));
			return item==null ? "" : item.Name+(item.IsHidden ? " (hidden)" : "");
		}

		///<summary>The patient picture warning for the chosen category (design 4.1), or "".</summary>
		public string GetRawCategoryWarning() {
			CaptureSettingRow row=RowRawCategory;
			if(row==null || _services.CategoryRule==null) {
				return "";
			}
			return _services.CategoryRule.GetWarning(DeviceSettingsState.ParseRawCategory(row.Text),"16-bit original","16-bit originals");
		}

		///<summary>New... is offered: the screen can create a category.</summary>
		public bool CanCreateCategory => _services.FuncCreateImageCategory!=null;

		///<summary>Creates an image category named name (design 4.1, Q3: no usage letters, not hidden, at the end; Setup and DefEdit permissions and the
		///DefEdit entry) and selects it in the RawCategory row. "" when done, or why not.</summary>
		public string CreateRawCategory(string name) {
			string nameTrimmed=(name??"").Trim();
			if(_services.FuncCreateImageCategory==null) {
				return "A category cannot be created here.";
			}
			if(!_services.Store.IsAuthorized(EnumPermType.Setup)) {
				return "Not authorized for Setup: no category was created.";
			}
			if(!_services.Store.IsAuthorized(EnumPermType.DefEdit)) {//as Setup > Definitions asks
				return "Not authorized for "+GroupPermissions.GetDesc(EnumPermType.DefEdit)+": no category was created.";
			}
			if(nameTrimmed=="" || nameTrimmed.Length>255 || nameTrimmed.Any(x => char.IsControl(x))) {
				return "Type a name for the category (at most 255 characters).";
			}
			if(_services.CategoryRule!=null && _services.CategoryRule.GetCategories().Any(x => string.Equals(x.Name,nameTrimmed,StringComparison.OrdinalIgnoreCase))) {
				return "An image category named \""+nameTrimmed+"\" already exists; choose it in the list.";
			}
			long defNum=_services.FuncCreateImageCategory(nameTrimmed);
			int idx=_listRows.IndexOf(RowRawCategory);
			if(idx>=0) {
				SetText(idx,defNum.ToString(CultureInfo.InvariantCulture));
			}
			return "";
		}

		///<summary>The category rules of a RawCategory value the validator cannot know (design 4.1): it exists, and it is not a mount template's default
		///category, so originals never land where staff file working images.</summary>
		private string GetRawCategoryProblem(CaptureSettingRow row) {
			if(row.Text=="" || row.Problem!="" || _services.CategoryRule==null) {
				return row.Problem;
			}
			long defNum=DeviceSettingsState.ParseRawCategory(row.Text);
			if(_services.CategoryRule.Find(defNum)==null) {
				return row.DisplayName+"="+row.Text+" is not an image category that exists.";
			}
			ImagingCapture.UI.MountTemplateCategory mountTemplate=(_services.FuncGetMountTemplates?.Invoke()??new List<ImagingCapture.UI.MountTemplateCategory>())
				.FirstOrDefault(x => x.DefaultCat==defNum);
			if(mountTemplate!=null) {
				return row.DisplayName+": \""+GetCategoryName(row.Text)+"\" is the default category of the mount template \""+mountTemplate.Description+"\"; the "
					+"16-bit originals need a category of their own.";
			}
			return "";
		}

		///<summary>The display rows were edited: the save turns the feature on, off or changes it, which needs one Test capture (design 4.1, Q5).</summary>
		public bool IsDisplayChanged => (RowDisplayItem!=null && RowDisplayItem.Text!=RowDisplayItem.BaselineText)
			|| (RowRawCategory!=null && RowRawCategory.Text!=RowRawCategory.BaselineText);
		#endregion IMG-DISP-2: the display image

		///<summary>Unless the settings are Verified: the gated values that differ from the ones last saved (changed outside Open Dental), which a save
		///accepts, each from its last saved value to the one loaded (design 9.3, 10.7). For this computer's keys that is the file and its check; for
		///the shared keys of a stored device (DEVSET) the database and the device's latest entry. The confirmation before Save lists them, and so do
		///the security-log entries, so that a value changed outside is never accepted unseen, also by a save that edits another key.</summary>
		public List<CaptureSettingChange> GetChangesOutside() {
			List<CaptureSettingChange> listChanges=new List<CaptureSettingChange>();
			foreach(CaptureSettingRow row in _listRows.Where(x => x.Def.IsGated && x.IsChangedOutside)) {
				bool isDatabase=row.IsFromDatabase || (row.ShareKind==CaptureSettingShareKind.Fixed && IsDeviceStored);
				bool isVerified=isDatabase ? DeviceView!=null && DeviceView.Status==DeviceSettingsStatus.Verified
					: SettingsCheck==null || SettingsCheck.IsVerified;
				if(isVerified) {
					continue;
				}
				CaptureSettingChange change=ToChange(row,row.SavedText??"",row.BaselineText);
				change.IsChangedOutside=true;
				listChanges.Add(change);
			}
			return listChanges;
		}

		private void Validate() {
			Dictionary<CaptureSettingDef,string> dictTexts=_listRows.ToDictionary(x => x.Def,x => x.Text);
			Dictionary<CaptureSettingDef,string> dictProblems=CaptureSettingsValidator.Validate(dictTexts,Device.ImagingDeviceNum);
			foreach(CaptureSettingRow row in _listRows) {
				string problem;
				row.Problem=dictProblems.TryGetValue(row.Def,out problem) ? problem : "";
				if(row.Def.Kind==CaptureSettingKind.ImageCategory) {
					row.Problem=GetRawCategoryProblem(row);
				}
			}
		}
		#endregion Methods - editing

		#region Methods - save
		///<summary>Saves the edited values (see the class summary). Never throws. Afterwards the screen shows the settings as saved (Load), unless
		///nothing was written.</summary>
		public CaptureSettingsSaveResult Save() {
			CaptureSettingsSaveResult result=new CaptureSettingsSaveResult();
			try {
				SaveCore(result);
			}
			catch(Exception ex) {
				result.Error=(result.IsSaved || result.IsDeviceSaved ? "The capture settings were saved, but then: " : "The capture settings could not be saved: ")
					+ex.Message;
			}
			return result;
		}

		private void SaveCore(CaptureSettingsSaveResult result) {
			if(!_services.Store.IsAuthorized(EnumPermType.Setup)) {
				result.Error="Not authorized for Setup: capture settings were not saved.";
				return;
			}
			if(HasProblems) {
				result.Error="Fix these values first: "+string.Join(" ",GetProblemTexts());
				return;
			}
			LocalCaptureConfig configBefore=LoadConfig();
			List<string> listChangedOnDisk=_listRows.Where(x => GetValue(configBefore,x)!=x.FileText).Select(x => x.DisplayName).ToList();
			if(listChangedOnDisk.Count>0) {
				result.IsFileChangedSinceLoad=true;
				result.Error="capture.ini was changed since this screen read it ("+string.Join(", ",listChangedOnDisk)+"). Nothing was saved. Read the "
					+"file again and review the values before saving.";
				return;
			}
			//Taken before the save loads the checks again: the values changed outside Open Dental that this save accepts.
			List<CaptureSettingChange> listChangesOutside=GetChangesOutside();
			if(IsDisplayChanged) {
				result.ListWarnings.Add(TextDisplayNeedsTest);//design 4.1, Q5: said on the save that changes either key
			}
			DateTime now=_services.FuncNow?.Invoke()??DateTime.Now;
			//DEVSET: the database first. A save cut off after it leaves this computer's file with leftovers, which are ignored; the other order could
			//lose values.
			if(!SaveDevice(result,listChangesOutside,now)) {
				return;
			}
			List<CaptureSettingRow> listRowsFile=_listRows.Where(x => GetFileTextAfter(x)!=x.FileText).ToList();
			bool isSharedChanged=listRowsFile.Any(x => x.Def.IsGated && x.Def.Section!=CaptureSettingsCatalog.SectionDevice);
			//The other devices whose verified hash a change of the shared keys would change, with their hash before the save.
			Dictionary<long,string> dictHashesVerified=isSharedChanged ? GetOtherDevicesVerified(configBefore,result) : new Dictionary<long,string>();
			string hashBefore=GatedSettingsHash.Compute(configBefore,Device.ImagingDeviceNum);
			foreach(CaptureSettingRow row in listRowsFile) {
				string textAfter=GetFileTextAfter(row);
				bool isOk=IsInFile(row) ? configBefore.Set(row.SectionName,row.Def.Key,textAfter) : configBefore.Remove(row.SectionName,row.Def.Key);
				if(!isOk) {
					result.Error=(result.IsDeviceSaved ? "The device's shared settings were saved in the database, but capture.ini was not: " : "Nothing was saved: ")
						+configBefore.LastError;
					Load();
					return;
				}
			}
			if(!configBefore.Save()) {
				result.Error=(result.IsDeviceSaved ? "The device's shared settings were saved in the database, but capture.ini was not: " : "")
					+configBefore.LastError;
				if(result.IsDeviceSaved) {
					Load();
				}
				return;
			}
			if(!string.IsNullOrWhiteSpace(configBefore.LastError)) {
				result.ListWarnings.Add(configBefore.LastError.Trim());
			}
			LocalCaptureConfig configAfter=LoadConfig();
			List<string> listNotReadBack=_listRows.Where(x => GetValue(configAfter,x)!=GetFileTextAfter(x)).Select(x => x.DisplayName).ToList();
			if(listNotReadBack.Count>0) {
				//Saved where it is not read from (the fallback path while the ProgramData file exists), or changed by someone else at once: the
				//values in effect are not the ones reviewed here, so no hash is logged for them.
				result.Error="capture.ini does not read back as saved ("+string.Join(", ",listNotReadBack)+"), so no security-log entry was written "
					+"and the settings count as not verified."+(result.ListWarnings.Count==0 ? "" : " "+string.Join(" ",result.ListWarnings));
				Load();
				return;
			}
			result.IsSaved=true;
			List<CaptureSettingChange> listChangesFileOutside=listChangesOutside.Where(x => !IsDatabaseRow(x)).ToList();
			List<CaptureSettingChange> listChanges=listChangesFileOutside.Concat(listRowsFile.Select(x => ToChange(x,x.FileText,GetFileTextAfter(x)))).ToList();
			string note=listRowsFile.Count==0 ? "Saved in Capture settings without changes: the values in the file were reviewed and accepted."
				: "Saved in Capture settings.";
			if(listChangesFileOutside.Count>0) {
				note+=" "+listChangesFileOutside.Count.ToString(CultureInfo.InvariantCulture)+" gated value(s) changed outside Open PMS - Dental since the "
					+"last save were accepted; each is listed from its last saved value to the one in the file.";
			}
			if(result.IsDeviceSaved) {
				note+=" The device's shared settings were saved in the database ("+DeviceSettingsLogEntry.FormatName+").";
			}
			CaptureSettingsLogEntry entry=BuildEntry(Device.ImagingDeviceNum,Device.Description,configAfter,hashBefore,now,listChanges,note);
			try {
				_services.Store.MakeLogEntry(EnumPermType.Setup,0,entry.ToLogText(),Device.ImagingDeviceNum);
				result.IsLogged=true;
				result.Entry=entry;
			}
			catch(Exception ex) {
				result.Error="The capture settings were saved, but the security-log entry could not be written ("+ex.Message+"), so they count as not "
					+"verified. Save them again.";
			}
			if(result.IsLogged) {
				LogShared(dictHashesVerified,configAfter,now,listRowsFile.Where(x => x.Def.IsGated && x.Def.Section!=CaptureSettingsCatalog.SectionDevice).ToList(),
					result);
			}
			Load();
		}

		///<summary>DEVSET: writes the device's shared settings to the database with their entry, when the device is not stored yet, their values or
		///ticks changed, or they are not the ones of the latest entry (the repair). Returns false, with result.Error, when nothing may be saved.</summary>
		private bool SaveDevice(CaptureSettingsSaveResult result,List<CaptureSettingChange> listChangesOutside,DateTime now) {
			if(_services.DeviceSettingsStore==null || DeviceView==null) {
				return true;
			}
			if(DeviceView.Status==DeviceSettingsStatus.Unknown) {
				result.Error="The device's shared settings could not be read from the database ("+DeviceView.ErrorText.Trim().TrimEnd('.')+"). Nothing "
					+"was saved.";
				return false;
			}
			long imagingDeviceNum=Device.ImagingDeviceNum;
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			List<string> listPerComputerKeys=new List<string>();
			foreach(CaptureSettingRow row in _listRows.Where(x => x.ShareKind!=CaptureSettingShareKind.None)) {
				if(row.IsShared) {
					if(row.Text!="") {
						dictValues[row.Def.Key]=row.Text;
					}
				}
				else if(!listPerComputerKeys.Contains(row.Def.Key,StringComparer.OrdinalIgnoreCase)) {
					listPerComputerKeys.Add(row.Def.Key);
				}
			}
			listPerComputerKeys.Sort(StringComparer.OrdinalIgnoreCase);
			int bytesSource=dictValues.Where(x => DeviceSettingsKeys.IsShareableSourceKey(x.Key))
				.Sum(x => Encoding.UTF8.GetByteCount(x.Key.Substring(TwainSourceSettings.KeyPrefix.Length)+"="+x.Value+";"));
			if(bytesSource>TwainSourceSettings.TextBytesMax) {
				result.Error="The shared driver settings are longer than the "+TwainSourceSettings.TextBytesMax+" bytes the driver takes. Nothing was saved.";
				return false;
			}
			string hashNew=DeviceSettingsHash.Compute(imagingDeviceNum,dictValues,listPerComputerKeys);
			if(DeviceView.IsStored && DeviceView.Status==DeviceSettingsStatus.Verified && hashNew==DeviceView.CurrentHash) {
				return true;
			}
			DeviceSettingsState stateOld=DeviceView.State;
			List<string> listChangedKeys=new List<string>();
			foreach(string key in DeviceSettingsKeys.ListFixedKeys.Concat(dictValues.Keys).Concat(stateOld.DictValues.Keys).Distinct(StringComparer.OrdinalIgnoreCase)) {
				string valueNew;
				dictValues.TryGetValue(key,out valueNew);
				if((valueNew??"")!=stateOld.GetValue(key) || (!stateOld.IsStored && (valueNew??"")!="")) {
					listChangedKeys.Add(key);
				}
			}
			if(!new HashSet<string>(listPerComputerKeys,StringComparer.OrdinalIgnoreCase).SetEquals(stateOld.ListPerComputerKeys)) {
				listChangedKeys.Add(ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS);
			}
			if(!stateOld.IsStored) {
				listChangedKeys.Add(ImagingDeviceSettings.KEY_STORED);
			}
			string note;
			if(!stateOld.IsStored) {
				note="Moved to the database from capture.ini on "+ComputerName+" in Capture settings: every computer uses these values now.";
			}
			else if(DeviceView.Status!=DeviceSettingsStatus.Verified) {
				note="Saved in Capture settings while the database's values were not the ones last saved ("+DeviceView.Status+"): the values shown were "
					+"reviewed and accepted.";
			}
			else {
				note="Saved in Capture settings.";
			}
			int countOutside=listChangesOutside.Count(x => IsDatabaseRow(x));
			if(countOutside>0) {
				note+=" "+countOutside.ToString(CultureInfo.InvariantCulture)+" value(s) changed outside Open PMS - Dental were accepted.";
			}
			DeviceSettingsLogEntry entry=new DeviceSettingsLogEntry {
				ImagingDeviceNum=imagingDeviceNum,
				DeviceDescription=Device.Description??"",
				ComputerName=ComputerName,
				DeviceSettingsHash=hashNew,
				PreviousDeviceSettingsHash=DeviceView.CurrentHash??"",
				DateTimeSaved=now,
				Note=note,
				ListChangedKeys=listChangedKeys,
				ListPerComputerKeys=listPerComputerKeys,
				DictValues=new Dictionary<string,string>(dictValues,StringComparer.OrdinalIgnoreCase),
			};
			List<ImagingDeviceSetting> listSettings=dictValues.OrderBy(x => DeviceSettingsKeys.IsFixedKey(x.Key) ? 0 : 1).ThenBy(x => x.Key,StringComparer.OrdinalIgnoreCase)
				.Select(x => new ImagingDeviceSetting { ImagingDeviceNum=imagingDeviceNum,SettingKey=x.Key,SettingValue=x.Value }).ToList();
			if(listPerComputerKeys.Count>0) {
				listSettings.Add(new ImagingDeviceSetting { ImagingDeviceNum=imagingDeviceNum,SettingKey=ImagingDeviceSettings.KEY_PER_COMPUTER_KEYS,
					SettingValue=string.Join("|",listPerComputerKeys) });
			}
			listSettings.Add(new ImagingDeviceSetting { ImagingDeviceNum=imagingDeviceNum,SettingKey=ImagingDeviceSettings.KEY_STORED,SettingValue="1" });
			try {
				_services.DeviceSettingsStore.Save(imagingDeviceNum,stateOld.Signature,listSettings,entry.ToLogText());
			}
			catch(ApplicationException ex) {
				result.IsDeviceChangedSinceLoad=ex.Message==ImagingDeviceSettings.TEXT_CHANGED || ex.Message==ImagingDeviceSettings.TEXT_LOCKED;
				result.Error=ex.Message+" Nothing was saved.";
				return false;
			}
			catch(Exception ex) {
				result.Error="The device's shared settings could not be saved in the database ("+ex.Message+"). Nothing was saved.";
				return false;
			}
			result.IsDeviceSaved=true;
			result.DeviceEntry=entry;
			return true;
		}

		///<summary>The change is of a shared key of a stored device (checked against the database).</summary>
		private bool IsDatabaseRow(CaptureSettingChange change) {
			CaptureSettingRow row=_listRows.FirstOrDefault(x => x.SectionName==change.Section && string.Equals(x.Def.Key,change.Key,StringComparison.OrdinalIgnoreCase));
			return row!=null && (row.IsFromDatabase || (row.ShareKind==CaptureSettingShareKind.Fixed && IsDeviceStored));
		}

		///<summary>DEVSET: the row's key stays in this computer's capture.ini after the save: not a shared row (with a database to share it in).</summary>
		private bool IsInFile(CaptureSettingRow row) {
			return row.ShareKind==CaptureSettingShareKind.None || !row.IsShared || _services.DeviceSettingsStore==null;
		}

		///<summary>The row's value in capture.ini after the save: its Text, or "" (removed) for a shared row.</summary>
		private string GetFileTextAfter(CaptureSettingRow row) {
			return IsInFile(row) ? row.Text : "";
		}

		///<summary>Each other imaging device whose settings were verified with configBefore: its ImagingDeviceNum and hash.</summary>
		private Dictionary<long,string> GetOtherDevicesVerified(LocalCaptureConfig configBefore,CaptureSettingsSaveResult result) {
			Dictionary<long,string> dictHashes=new Dictionary<long,string>();
			List<ImagingDevice> listImagingDevices;
			try {
				listImagingDevices=_services.Store.GetImagingDevices()??new List<ImagingDevice>();
			}
			catch(Exception ex) {
				result.ListWarnings.Add("The other imaging devices could not be read ("+ex.Message+"); their capture settings may count as changed outside "
					+"Open PMS - Dental until they are saved again.");
				return dictHashes;
			}
			foreach(long imagingDeviceNum in listImagingDevices.Where(x => x!=null).Select(x => x.ImagingDeviceNum)
				.Where(x => x>0 && x!=Device.ImagingDeviceNum).Distinct())
			{
				CaptureSettingsCheck check=CaptureSettingsCheck.Run(configBefore,imagingDeviceNum,ComputerName,x => _services.Store.GetSetupLogEntries(x));
				if(check.IsVerified) {
					dictHashes[imagingDeviceNum]=check.CurrentHash;
				}
			}
			return dictHashes;
		}

		private void LogShared(Dictionary<long,string> dictHashesVerified,LocalCaptureConfig configAfter,DateTime now,List<CaptureSettingRow> listRowsShared,
			CaptureSettingsSaveResult result)
		{
			List<ImagingDevice> listImagingDevices=null;
			foreach(KeyValuePair<long,string> pair in dictHashesVerified) {
				string hashAfter=GatedSettingsHash.Compute(configAfter,pair.Key);
				if(hashAfter==pair.Value) {
					continue;
				}
				if(listImagingDevices==null) {
					listImagingDevices=_services.Store.GetImagingDevices()??new List<ImagingDevice>();
				}
				string description=listImagingDevices.FirstOrDefault(x => x!=null && x.ImagingDeviceNum==pair.Key)?.Description??"";
				CaptureSettingsLogEntry entryShared=BuildEntry(pair.Key,description,configAfter,pair.Value,now,
					listRowsShared.Select(x => ToChange(x,x.FileText,GetFileTextAfter(x))).ToList(),
					"Shared [Session] or [Twain] keys changed in Capture settings for device "+Device.ImagingDeviceNum.ToString(CultureInfo.InvariantCulture)
						+" ("+Device.Description+"); this device's own section is unchanged.");
				try {
					_services.Store.MakeLogEntry(EnumPermType.Setup,0,entryShared.ToLogText(),pair.Key);
					result.ListEntriesShared.Add(entryShared);
				}
				catch(Exception ex) {
					result.ListWarnings.Add("The security-log entry for device "+pair.Key.ToString(CultureInfo.InvariantCulture)+" could not be written ("
						+ex.Message+"); its capture settings count as changed outside Open PMS - Dental until they are saved again.");
				}
			}
		}

		private CaptureSettingsLogEntry BuildEntry(long imagingDeviceNum,string description,LocalCaptureConfig configAfter,string hashBefore,DateTime now,
			List<CaptureSettingChange> listChanges,string note)
		{
			CaptureSettingsLogEntry entry=new CaptureSettingsLogEntry {
				ImagingDeviceNum=imagingDeviceNum,
				DeviceDescription=description??"",
				ComputerName=ComputerName,
				FilePath=configAfter.PathLoaded??configAfter.PathSaved??"",
				GatedSettingsHash=GatedSettingsHash.Compute(configAfter,imagingDeviceNum),
				PreviousGatedSettingsHash=hashBefore??"",
				DateTimeSaved=now,
				Note=note,
				ListChanges=listChanges,
			};
			string schemaErrorAfter;
			foreach(CaptureSettingDef settingDef in CaptureSettingsCatalog.GetSettings(imagingDeviceNum,configAfter,null,out schemaErrorAfter).Where(x => x.IsGated)) {
				entry.DictGatedValues[settingDef.Label]=configAfter.GetString(settingDef.GetSectionName(imagingDeviceNum),settingDef.Key,"").Trim();
			}
			return entry;
		}

		private static CaptureSettingChange ToChange(CaptureSettingRow row,string oldValue,string newValue) {
			return new CaptureSettingChange { Section=row.SectionName,Key=row.Def.Key,OldValue=oldValue,NewValue=newValue,IsGated=row.Def.IsGated };
		}
		#endregion Methods - save

		private LocalCaptureConfig LoadConfig() {
			return _services.FuncLoadConfig?.Invoke()??LocalCaptureConfig.Load((string)null);
		}

		private static string GetValue(LocalCaptureConfig config,CaptureSettingRow row) {
			return (config.GetString(row.SectionName,row.Def.Key,"")??"").Trim();
		}
	}
}
