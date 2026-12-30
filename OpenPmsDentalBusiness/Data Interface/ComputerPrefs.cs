using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using System.Net;
using System.Reflection;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class ComputerPrefs {
		///<summary>Null prior to conversion script, then it always has a value.</summary>
		private static ComputerPref _computerPrefLocal;
		///<summary>Used when updating so that we only update columns that changed.</summary>
		private static ComputerPref _computerPrefLocalOld;
		///<summary>Used when initially loading GetForLocalComputer(). Lets us display the warning about duplicate computer names only once.</summary>
		private static bool _didShowError=false;
		///<summary>MA-ROUTE-1: this computer's settings on their way to the OpenPMS API.</summary>
		private static readonly Api.SetupLists.WorkstationSettingsQueue _workstationSettingsQueue=new Api.SetupLists.WorkstationSettingsQueue(null,
			(computerPrefSent,computerPrefStored) => _tupleSaved=Tuple.Create(computerPrefSent,computerPrefStored));
		///<summary>MA-ROUTE-1: the last save of this computer's settings, as they were sent and as they are stored now, until LocalComputer is asked for next: the
		///background save never changes what a window is using.</summary>
		private static volatile Tuple<ComputerPref,ComputerPref> _tupleSaved;

		///<summary>RD-9: what the program starts with while this computer's settings can't be asked for: through the OpenPMS API before anybody has signed in, or while it is away. Never saved.</summary>
		private static ComputerPref _computerPrefWaiting;

		public static ComputerPref LocalComputer{
			get {
				if(_computerPrefLocal==null) {
					ComputerPref computerPref=TryGetForLocalComputer();
					if(computerPref==null) {
						return _computerPrefWaiting??=GetDefaultComputerPref(ODEnvironment.MachineName);
					}
					_computerPrefLocal=computerPref;
					_computerPrefLocalOld=_computerPrefLocal.Copy();
				}
				TakeSaved();
				return _computerPrefLocal;
			}
			//set {
				//I don't think this gets used.
			//}
		}

		///<summary>MA-ROUTE-1: what another computer changed in this one's settings (Reset Zoom, simple graphics) is taken over after a save, as the program that saves
		///them itself reads them again. What this computer changed since that save stays.</summary>
		private static void TakeSaved() {
			Meth.NoCheckMiddleTierRole();
			Tuple<ComputerPref,ComputerPref> tupleSaved=_tupleSaved;
			if(tupleSaved==null || _computerPrefLocal==null) {
				return;
			}
			_tupleSaved=null;
			Api.SetupLists.ApiWorkstations.TakeStored(_computerPrefLocal,tupleSaved.Item1,tupleSaved.Item2);
			_computerPrefLocalOld=tupleSaved.Item2.Copy();
		}

		public static bool IsLocalComputerNull(){
			Meth.NoCheckMiddleTierRole();
			return _computerPrefLocal is null;
		}

		///<summary>RD-9: null when this computer's settings are read through the OpenPMS API and nobody is signed in yet, or it does not answer: they are asked for again next time. From the database never null.</summary>
		private static ComputerPref TryGetForLocalComputer() {
			Meth.NoCheckMiddleTierRole();
			if(!Api.ApiRouting.IsReadInThisBuild(Api.ApiArea.SetupLists)) {
				return GetForLocalComputer();
			}
			if(Security.CurUser==null) {
				return null;
			}
			try {
				List<ComputerPref> listComputerPrefs=GetRows(ODEnvironment.MachineName);
				return listComputerPrefs==null ? null : MakeFrom(ODEnvironment.MachineName,listComputerPrefs);
			}
			catch(Api.ApiException ex) {
				Api.ApiLog.Write("RD-9: this workstation's settings were not read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>Returns the computer preferences for the computer which this instance of Open Dental is running on.</summary>
		private static ComputerPref GetForLocalComputer(){
			Meth.NoCheckMiddleTierRole();
			return GetForComputer(ODEnvironment.MachineName);
		}

		///<summary>Returns the computer preferences for the computer with the passed in computer name.</summary>
		public static ComputerPref GetForComputer(string computerName){
			Meth.NoCheckMiddleTierRole();
			return MakeFrom(computerName,GetRows(computerName));
		}

		private static ComputerPref MakeFrom(string computerName,List<ComputerPref> listComputerPrefs) {
			Meth.NoCheckMiddleTierRole();
			ComputerPref computerPref;
			if(listComputerPrefs==null){
				//In case of database error, just use default graphics settings so that it is possible for the program to start.
				return GetDefaultComputerPref(computerName);
			}
			if(listComputerPrefs.Count>1){
				//Should never happen (would only happen if the primary key showed up more than once).
				if(!_didShowError) {
					//This shows a dialog box, which causes paint to call this again. Recursive bad stuff happens, so we essentially only want to show this once.
					_didShowError=true;
					Logger.openlog.LogMB("Error in the database computerpref table. The computer name '"
						+POut.String(computerName)+"' is a ComputerName in multiple records. Please run the "
						+$"database maintenance method {POut.String(nameof(DatabaseMaintenances.ComputerPrefDuplicates))}, then call us for help if you still get this message.",
						Logger.Severity.WARNING);
				}
			}
			if(listComputerPrefs.Count==1){
				return listComputerPrefs[0];
			}
			//Computer pref row does not yet exist for this computer.
			//In version 21.3, we transitioned from using Dns.GetHostName() to ODEnvironment.MachineName for the ComputerPref.ComputerName.
			//If the user is coming from the older version, we want to copy their preferences so they do not get reset when we use ODEnvironment instead of Dns.
			//For example, in the old version, there would only be one entry for an app server. This will copy the computerpref of the server and use it for each client.
			//If there exists a database entry for computerName=Dns.GetHostName(), use those preferences as a template for the new ComputerPref.
			//Otherwise, use the default preferences from GetDefaultComputerPref();
			listComputerPrefs=GetRows(Dns.GetHostName());
			if(listComputerPrefs==null){
				//In case of database error, just use default graphics settings so that it is possible for the program to start.
				return GetDefaultComputerPref(computerName);
			}
			if(listComputerPrefs.Count>=1){
				//There should not be more than 1 row in the table, but if there are then we will just use the first row as the template.
				computerPref=listComputerPrefs[0];
				computerPref.ComputerName=computerName;
			}
			else{
				//There is not a ComputerPref entry for this DNS host name. Use the default preferences.
				computerPref=GetDefaultComputerPref(computerName);
			}
			if(!Api.SetupLists.SetupListCalls.IsDirect()) {//MA-ROUTE-1
				CreateThroughApi(computerPref);
				return computerPref;
			}
			Insert(computerPref);//Create default prefs for the specified computer. Also sets primary key in our computerPref object.
			return computerPref;
		}

		private static bool IsThisComputer(string computerName) {
			Meth.NoCheckMiddleTierRole();
			return string.Equals(computerName,ODEnvironment.MachineName,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>MA-ROUTE-1: computerPref as the program starts with it. This computer's are added in the background (after sign-in, if nobody is signed in yet);
		///another's, asked for by a window, at once, and stay without a key when the OpenPMS API cannot add them.</summary>
		private static void CreateThroughApi(ComputerPref computerPref) {
			Meth.NoCheckMiddleTierRole();
			computerPref.ComputerPrefNum=0;//not the key of the host's, whose settings it may start with
			if(IsThisComputer(computerPref.ComputerName)) {
				_workstationSettingsQueue.Save(computerPref,computerPref);
				return;
			}
			try {
				if(Api.SetupLists.SetupListCalls.IsRouted()) {
					Api.SetupLists.ApiWorkstations.CreateSettings(computerPref);
				}
			}
			catch(Api.ApiException ex) {
				Api.ApiLog.Write("MA-ROUTE-1: a workstation's settings were not added: "+ex.ToLogLine());
			}
		}

		///<summary>MA-ROUTE-1: this computer's settings that could not be saved are tried again.</summary>
		public static void RetrySaves() {
			Meth.NoCheckMiddleTierRole();
			_workstationSettingsQueue.Retry();
		}

		///<summary>MA-ROUTE-1: waits a moment for this computer's settings to be saved, before the sign-in's session ends. Nothing to wait for while the program
		///saves them itself.</summary>
		public static void FinishSaves() {
			Meth.NoCheckMiddleTierRole();
			_workstationSettingsQueue.Finish(Api.SetupLists.ApiWorkstations.TimeoutClosing);
			Api.PatientsArea.BackgroundSaves.Shared.WaitForClosing(Api.SetupLists.ApiWorkstations.TimeoutClosing);//MA-ROUTE-PAT: a note saved as the program closed
		}

		///<summary>Returns a ComputerPref object with the default preferences and the given computer name.</summary>
		private static ComputerPref GetDefaultComputerPref(string computerName) {
			Meth.NoCheckMiddleTierRole();
			ComputerPref computerPref=new ComputerPref();
			//The four Suni columns are not used (Suni support is removed, Open Dental 26.2); new rows keep the values they always had.
			computerPref.SensorType="D";
			computerPref.SensorPort=0;
			computerPref.SensorExposure=1;
			computerPref.SensorBinned=false;
			computerPref.AtoZpath="";
			computerPref.TaskKeepListHidden=false; //show docked task list on this computer 
			computerPref.TaskDock=0; //bottom
			computerPref.TaskX=900;
			computerPref.TaskY=625;
			computerPref.ComputerName=computerName;
			computerPref.DirectXFormat="";
			computerPref.ScanDocSelectSource=false;
			computerPref.ScanDocShowOptions=false;
			computerPref.ScanDocDuplex=false;
			computerPref.ScanDocGrayscale=false;
			computerPref.ScanDocResolution=150;//default suggested in FormImagingSetup
			computerPref.ScanDocQuality=40;//default suggested in FormImagingSetup
			computerPref.GraphicsSimple=DrawingMode.DirectX;
			computerPref.NoShowLanguage=false;
			return computerPref;
		}

		///<summary>The computer's settings: one row, but for an old duplicate; none when it has none yet. Null when the database could not be asked; throws ApiException when the OpenPMS API could not, so that no window
		///shows defaults and saves them over what is there.</summary>
		private static List<ComputerPref> GetRows(string computerName) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//RD-9
				return Api.Rows.ApiRows.List(new Api.Rows.ComputerPrefFilter { ComputerName=computerName });
			}
			DataTable table=GetPrefsForComputer(computerName);
			return table==null ? null : Crud.ComputerPrefCrud.TableToList(table);
		}

		///<summary>Gets from database. Should not be called by external classes.</summary>
		public static DataTable GetPrefsForComputer(string computerName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),computerName);
			}
			string command="SELECT * FROM computerpref WHERE ComputerName='"+POut.String(computerName)+"'";//ignores case
			try {
				return Db.GetTable(command);
			} 
			catch {
				return null;//Maybe for conversion from older version of OD?
			}
		}

		///<summary>Should not be called by external classes.</summary>
		public static long Insert(ComputerPref computerPref) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				computerPref.ComputerPrefNum=Meth.GetLong(MethodBase.GetCurrentMethod(),computerPref);
				return computerPref.ComputerPrefNum;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("computerpref");
			return Crud.ComputerPrefCrud.Insert(computerPref);
		}

		///<summary>Any time this is called, ComputerPrefs.LocalComputer MUST be passed in.
		///It will have already been changed for local use, and this saves it for next time.</summary>
		public static void Update(ComputerPref computerPref) {
			Meth.NoCheckMiddleTierRole();
			if(ReferenceEquals(computerPref,_computerPrefWaiting)) {
				return;//RD-9: what is stored is not known, and would be written over
			}
			if(!Api.SetupLists.SetupListCalls.IsDirect()) {//MA-ROUTE-1: in the background; a setting of this computer never stops work
				_workstationSettingsQueue.Save(computerPref,_computerPrefLocalOld??computerPref);
				return;
			}
			Update(computerPref,_computerPrefLocalOld);
		}

		///<summary>Updates the database with computerPrefNew.  Returns true if changes were needed or if computerPrefOld is null.
		///Automatically clears out class-wide variables if any changes were needed.</summary>
		public static bool Update(ComputerPref computerPrefNew,ComputerPref computerPrefOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				bool wasUpdateNeeded=Meth.GetBool(MethodBase.GetCurrentMethod(),computerPrefNew,computerPrefOld);
				if(!wasUpdateNeeded) {
					return wasUpdateNeeded;
				}
				//If we are running Middle Tier, we need to make sure these variables are reset on the client.
				//_localComputer=null;
				//_localComputerOld=null;
				_computerPrefLocal=GetForLocalComputer();
				_computerPrefLocalOld=_computerPrefLocal.Copy();
				return wasUpdateNeeded;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return UpdateThroughApi(computerPrefNew,computerPrefOld);
			}
			bool hadChanges=false;
			if(computerPrefOld==null) {
				Crud.ComputerPrefCrud.Update(computerPrefNew);
				hadChanges=true;//Assume that there were database changes.
			}
			else {
				hadChanges=Crud.ComputerPrefCrud.Update(computerPrefNew,computerPrefOld);
			}
			if(!hadChanges) {
				return hadChanges;
			}
			//DB was updated, may also contain other changes from other WS.
			//Set to null so that we can go to DB again when needed, ensures _localComputer is never stale.
			//_localComputer=null;
			//_localComputerOld=null;
			_computerPrefLocal=GetForLocalComputer();
			_computerPrefLocalOld=_computerPrefLocal.Copy();
			return hadChanges;
		}

		///<summary>MA-ROUTE-1: the columns that differ, at once, for a window (Graphics, also another computer's). Throws ApiException.</summary>
		private static bool UpdateThroughApi(ComputerPref computerPrefNew,ComputerPref computerPrefOld) {
			Meth.NoCheckMiddleTierRole();
			bool isThisComputer=IsThisComputer(computerPrefNew.ComputerName);
			if(computerPrefNew.ComputerPrefNum==0 && isThisComputer) {
				computerPrefNew.ComputerPrefNum=_workstationSettingsQueue.GetComputerPrefNum();
			}
			if(computerPrefNew.ComputerPrefNum==0) {
				ComputerPref computerPrefStored=computerPrefOld.Copy();
				Api.SetupLists.ApiWorkstations.CreateSettings(computerPrefStored);
				computerPrefNew.ComputerPrefNum=computerPrefStored.ComputerPrefNum;
			}
			ComputerPref computerPrefStoredNow=Api.SetupLists.ApiWorkstations.UpdateSettings(computerPrefNew,computerPrefOld,isBackground:false);
			if(isThisComputer) {
				_workstationSettingsQueue.NoteStored(computerPrefNew,computerPrefOld);
				if(computerPrefStoredNow!=null) {
					_tupleSaved=Tuple.Create(computerPrefNew.Copy(),computerPrefStoredNow);
				}
			}
			return computerPrefStoredNow!=null;
		}

		///<summary>MA-ROUTE-1: the keys of the computer's settings (one, but for an old duplicate); none when it has none yet.</summary>
		private static List<long> GetComputerPrefNums(string computerName) {
			Meth.NoCheckMiddleTierRole();
			return (GetRows(computerName)??new List<ComputerPref>()).ConvertAll(x => x.ComputerPrefNum);
		}

		///<summary>Sets the GraphicsSimple column to 1.  Added to fix machines (lately tablets) that are having graphics problems and cannot start OpenPmsDental.</summary>
		///<summary>Remembers terminalId as the card terminal this workstation used last (computerpref.CreditCardTerminalId, Open Dental 25.1), so the
		///PayConnect window preselects it next time. Writes only when the value changes.</summary>
		public static void UpdateCreditCardTerminalId(string terminalId) {
			Meth.NoCheckMiddleTierRole();
			terminalId=(terminalId??"").Trim();
			if(terminalId.Length>255) {
				return;//Not a terminal ID PayConnect issued; the column is varchar(255).
			}
			ComputerPref computerPref=LocalComputer;
			if(computerPref.CreditCardTerminalId==terminalId) {
				return;
			}
			computerPref.CreditCardTerminalId=terminalId;
			Update(computerPref);
		}

		///<summary>The card terminal this workstation used last, or "".</summary>
		public static string GetCreditCardTerminalId() {
			Meth.NoCheckMiddleTierRole();
			return LocalComputer.CreditCardTerminalId??"";
		}

		///<summary>Setup > Computers' "Use Simple Graphics": the computer draws the Simple 2D chart from its next start. Writes GraphicsSimple=1 (Simple 2D)
		///and, since TC-8b (ENG-6), GraphicsUseDirectX11=2 ("Do not use" the 3D tooth chart), because only "Do not use" lets GraphicsSimple apply (ENG-2).
		///Open Dental's manual says the button switches the computer "to use Simple Graphics" when it cannot open its graphics settings; whether Open
		///Dental 26.2 also sets its DirectX 11 setting is not public (its 24.3 source wrote GraphicsSimple only), so this is the closest documented
		///reading (od-unknown, docs/port-notes/TC-8b.md).</summary>
		public static void SetToSimpleGraphics(string computerName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),computerName);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				GetComputerPrefNums(computerName).ForEach(x => Api.SetupLists.ApiWorkstations.SimplifyGraphics(x));//logged by the API
				return;
			}
			string command="UPDATE computerpref SET GraphicsSimple=1,GraphicsUseDirectX11="+POut.Int((int)YN.No)
				+" WHERE ComputerName='"+POut.String(computerName)+"'";
			Db.NonQ(command);
		}

		public static void ResetZoom(string computerName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),computerName);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				GetComputerPrefNums(computerName).ForEach(x => Api.SetupLists.ApiWorkstations.ResetZoom(x));//logged by the API
				return;
			}
			string command="UPDATE computerpref SET Zoom=0 WHERE ComputerName='"+POut.String(computerName)+"'";
			Db.NonQ(command);
		}

		///<summary>Updates the local computerpref's ComputerOS if it is different than what is stored.</summary>
		public static void UpdateLocalComputerOS() {
			Meth.NoCheckMiddleTierRole();
			string stringPlatformId=POut.String(Environment.OSVersion.Platform.ToString());
			if(LocalComputer.ComputerOS.ToString()==stringPlatformId) {//We only want to update this column if there is indeed a difference between values.
				return;
			}
			if(!Api.SetupLists.SetupListCalls.IsDirect()) {//MA-ROUTE-1
				if(Enum.TryParse(stringPlatformId,out PlatformOD platformOD)) {
					LocalComputer.ComputerOS=platformOD;
					Update(LocalComputer);
				}
				return;
			}
			UpdateComputerOS(stringPlatformId,ComputerPrefs.LocalComputer.ComputerPrefNum);
			//_localComputer=null;//Setting to null will trigger LocalComputer to update from DB next time it is accessed.
			_computerPrefLocal=GetForLocalComputer();
			_computerPrefLocalOld=_computerPrefLocal.Copy();
		}

		///<summary>Updates the ComputerOS for the computerPrefNum passed in.</summary>
		public static void UpdateComputerOS(string platformId,long computerPrefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),platformId,computerPrefNum);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("computerpref");
			//We have to use a query and not the normal Update(computerPref) method because the 
			//Environment.OSVersion.Platform enum is different than the computerpref.ComputerOS enum.
			string command="UPDATE computerpref SET ComputerOS = '"+POut.String(platformId)+"' "
				+"WHERE ComputerPrefNum = "+POut.Long(computerPrefNum);
			Db.NonQ(command);
		}
	}

	
}
