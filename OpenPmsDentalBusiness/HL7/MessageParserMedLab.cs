using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.FileIO;
using OpenPmsDentalBusiness.VendorDirect.DentalXChange;

namespace OpenPmsDentalBusiness.HL7 {
	///<summary>This is the engine that will parse our incoming HL7 messages for MedLab interfaces.</summary>
	public class MessageParserMedLab {
		private static bool _isVerboseLogging;
		private static MedLab _medLabCur;
		private static MedLabResult _medLabResultCur;
		private static Patient _patCur;
		private static HL7Def _defCur;
		private static string _msgArchiveFilePath;
		private static List<long> _medLabNumList;
		//key is facility footnote ID linked to value List<MedLabFacilityNum>.  Each key should only link to a single MedLabFacility, but if a result came
		//from more than one facility, the same footnote ID could point to more than one facility and result in multiple MedLabAttach rows to link the
		//result to multiple facilities
		private static Dictionary<string,List<long>> _dictFacilityCodeNum;
		private static string _medicaidIdCur;
		private static bool _isFirstObr;
		private static bool _isObsValueNte;
		private static int _countFilesNotStored;
		private static bool _isPatByNumber;//_patCur was found by our own number in the message (PID.2), whatever its name says
		private static bool _isOneTimeReading;//of old messages: no alert
		private static bool _isAnotherPatient;//the lab went into a chart by its number, and the message gives another name or birth date
		private const string REFUSED="Could not process the MedLab HL7 message.  ";
		///<summary>What is being read is kept in the static fields above, so one message at a time: the HL7 service reads one after another, but a middle tier server can be asked for two at once.</summary>
		private static readonly object _lock=new object();

		///<summary>Processes the msg and creates the MedLab, MedLabResult, MedLabSpecimen, MedLabFacility, and MedLabAttach objects.
		///Stores the msgArchiveFileName for each MedLab object created from the inbound message.
		///Each message will result in one MedLab object for each repitition of the ORC/OBR observation group in the message.
		///Each of the MedLab objects created will be linked to the msgArchiveFileName supplied.
		///Each repetition of the OBX result group will result in a MedLabResult object.
		///This returns a list of the MedLab.MedLabNums for all MedLab objects created from this message.
		///Use selectedPat to manually specify the patient to attach the objects and embedded files to.  Used when a patient could not be located using
		///the original message PID segment info and the user has now manually selected a patient.  The ZEF segments would not have been processed if a
		///patient could not be located and once the user selects the patient we will need to re-process the message to create the embedded PDFs.</summary>
		public static List<long> Process(MessageHL7 msg,string msgArchiveFilePath,bool isVerboseLogging,Patient selectedPat=null) {
			return Process(msg,msgArchiveFilePath,isVerboseLogging,out int _,selectedPat);
		}

		///<summary>As the other one, and says how many embedded files could not be stored: no PDF, or not whole.  The log has a line with the reason for each, and the message's own file keeps them.
		///A message that is built wrong is refused with an exception before anything is written.</summary>
		public static List<long> Process(MessageHL7 msg,string msgArchiveFilePath,bool isVerboseLogging,out int countFilesNotStored,Patient selectedPat=null) {
			lock(_lock) {
				_isOneTimeReading=false;
				List<long> listMedLabNums=ProcessMessage(msg,msgArchiveFilePath,isVerboseLogging,selectedPat);
				countFilesNotStored=_countFilesNotStored;
				return listMedLabNums;
			}
		}

		///<summary>An old message read again (MedLabs.ReconcileOld): as Process, but it raises no alert, and says when the lab went into a chart by its number with another name or birth date.</summary>
		public static List<long> ProcessOld(MessageHL7 msg,string msgArchiveFilePath,out int countFilesNotStored,out bool isAnotherPatient) {
			lock(_lock) {
				_isOneTimeReading=true;
				List<long> listMedLabNums=ProcessMessage(msg,msgArchiveFilePath,isVerboseLogging:false,selectedPat:null);
				countFilesNotStored=_countFilesNotStored;
				isAnotherPatient=_isAnotherPatient;
				return listMedLabNums;
			}
		}

		///<summary>Why Process would refuse this message, in its words, or null when it would read it.  Writes nothing.  Throws when no MedLab definition is enabled.</summary>
		public static string GetRefusal(MessageHL7 msg) {
			return GetRefusal(GetDefMessage(GetDefEnabled(),msg),msg);
		}

		private static HL7Def GetDefEnabled() {
			HL7Def def=HL7Defs.GetOneDeepEnabled(true);
			if(def==null) {
				throw new ODException(REFUSED+"No MedLab HL7 definition is enabled.");
			}
			return def;
		}

		///<summary>Null when there is none.  For now there are only incoming ORU messages supported, so there should only be one defined message type and it should be inbound.</summary>
		private static HL7DefMessage GetDefMessage(HL7Def def,MessageHL7 msg) {
			return def.hl7DefMessages.Find(x => x.MessageType==msg.MsgType && x.InOrOut==InOutHL7.Incoming);
		}

		///<summary>The whole message is checked before the first write.  For MedLab interfaces, we limit the ability to rearrange the message structure: MSH and PID first, then the optional NK1 and the notes of
		///the patient, then the orders, each beginning with its ORC, and at the end one or more ZPS.</summary>
		private static string GetRefusal(HL7DefMessage hl7defmsg,MessageHL7 msg) {
			if(hl7defmsg==null) {//No message definition matches this message's MessageType and is Incoming
				return REFUSED+"There is no definition for this type of message in the enabled MedLab HL7Def.";
			}
			if(hl7defmsg.ListHL7DefSegments.Count<2 || msg.Segments.Count<2) {
				return REFUSED+"The message or message definition for this type of message does not contain the correct number of segments.";
			}
			if(hl7defmsg.ListHL7DefSegments[1].SegmentName!=SegmentNameHL7.PID || msg.Segments[1].Name!=SegmentNameHL7.PID) {
				return REFUSED+"The second segment in the message or message definition is not the PID segment.";
			}
			if(hl7defmsg.ListHL7DefSegments[0].SegmentName!=SegmentNameHL7.MSH || msg.Segments[0].Name!=SegmentNameHL7.MSH) {
				return REFUSED+"The first segment in the message or the message definition is not the MSH segment.";
			}
			bool hasOrc=false;
			bool hasZps=false;
			for(int i=2;i<msg.Segments.Count;i++) {
				SegmentNameHL7 segName=msg.Segments[i].Name;
				SegmentNameHL7 prevSegName=msg.Segments[i-1].Name;
				if(hasZps && segName!=SegmentNameHL7.ZPS) {
					return REFUSED+"There is a "+segName.ToString()+" segment after a ZPS segment.  Incorrect message structure.";
				}
				switch(segName) {
					case SegmentNameHL7.MSH:
					case SegmentNameHL7.PID://the orders after it are perhaps another patient's
						return REFUSED+"There is a second "+segName.ToString()+" segment.  Incorrect message structure.";
					case SegmentNameHL7.NK1:
						if(prevSegName!=SegmentNameHL7.PID) {
							return REFUSED+"The NK1 segment was in the wrong position.  Incorrect message structure.";
						}
						continue;
					case SegmentNameHL7.NTE:
						//the PID level NTE segments can follow after the PID segment, the optional NK1 segment, or other repetitions of the NTE segment
						if(!hasOrc && prevSegName!=SegmentNameHL7.PID && prevSegName!=SegmentNameHL7.NK1 && prevSegName!=SegmentNameHL7.NTE) {
							return REFUSED+"Found a NTE segment before an ORC segment but after a "+prevSegName.ToString()+" segment.  Incorrect message structure.";
						}
						continue;
					case SegmentNameHL7.ORC:
						hasOrc=true;
						continue;
					case SegmentNameHL7.OBR:
					case SegmentNameHL7.OBX:
					case SegmentNameHL7.ZEF:
					case SegmentNameHL7.SPM:
						if(!hasOrc) {
							return REFUSED+"There is a "+segName.ToString()+" segment before the first ORC segment.  Incorrect message structure.";
						}
						continue;
					case SegmentNameHL7.ZPS:
						hasZps=true;
						continue;
				}
			}
			if(!hasOrc) {
				return REFUSED+"There is no ORC segment.  Incorrect message structure.";
			}
			if(!hasZps) {
				return REFUSED+"There is no ZPS segment.  Incorrect message structure.";
			}
			foreach(SegmentNameHL7 segName in new[] { SegmentNameHL7.ORC,SegmentNameHL7.OBR,SegmentNameHL7.OBX,SegmentNameHL7.ZPS }) {
				if(msg.Segments.Exists(x => x.Name==segName) && GetSegDefByName(hl7defmsg,segName,SegmentNameHL7.Unknown)==null) {
					return REFUSED+"The message definition for this type of message did not contain a "+segName.ToString()+" segment definition.";
				}
			}
			return null;
		}

		private static List<long> ProcessMessage(MessageHL7 msg,string msgArchiveFilePath,bool isVerboseLogging,Patient selectedPat) {
			_isVerboseLogging=isVerboseLogging;
			_countFilesNotStored=0;
			_isPatByNumber=false;
			_isAnotherPatient=false;
			_msgArchiveFilePath=msgArchiveFilePath;
			_medLabNumList=new List<long>();
			_medLabCur=null;//make sure the last medlab object is cleared out
			_medLabResultCur=null;
			_patCur=null;
			_defCur=GetDefEnabled();
			HL7DefMessage hl7defmsg=GetDefMessage(_defCur,msg);
			string refusal=GetRefusal(hl7defmsg,msg);
			if(refusal!=null) {
				throw new Exception(refusal);
			}
			#region Locate Patient
			HL7DefSegment pidSegDef=hl7defmsg.ListHL7DefSegments[1];
			SegmentHL7 pidSegCur=msg.Segments[1];
			if(selectedPat==null) {
				//get the patient from the PID segment
				_patCur=GetPatFromPID(pidSegDef,pidSegCur);
			}
			if(_patCur==null) {//if no patient is located using PID segment or if selectedPat is not null, use selectedPat
				_patCur=selectedPat;//selectedPat could be null as well, but null _patCur is handled
			}
			#endregion Locate Patient
			SegmentHL7 mshSegCur=msg.Segments[0];
			//The first ORC (order) repeatable group begins after the PID segment, the optional NK1 segment, which is not processed, and the optional and repeatable NTE segment.
			int indexFirstOrc=msg.Segments.FindIndex(x => x.Name==SegmentNameHL7.ORC);
			int indexFirstZps=msg.Segments.FindIndex(x => x.Name==SegmentNameHL7.ZPS);
			List<SegmentHL7> listNteSegs=msg.Segments.Take(indexFirstOrc).Where(x => x.Name==SegmentNameHL7.NTE).ToList();
			List<SegmentHL7> listZpsSegs=msg.Segments.Skip(indexFirstZps).ToList();
			#region Process Order Observations
			//We can process the ZPS segments before any of the other segments and then link each of the
			//MedLab objects created to each of the MedLabFacilities referenced by the ZPSs
			ProcessSeg(hl7defmsg,listZpsSegs,msg);
			_isFirstObr=true;
			SegmentHL7 orcSegCur=null;
			bool hasObr=false;//of the current order
			void StartOrder() {
				//for every repetition of the order observation, process the MSH, PID and PID level NTE segments for a new MedLab object
				ProcessSeg(hl7defmsg,new List<SegmentHL7> { mshSegCur },msg);//instatiates a new MedLab object _medLabCur and inserts to get PK
				ProcessSeg(hl7defmsg,new List<SegmentHL7> { pidSegCur },msg);
				if(listNteSegs.Count>0) {
					ProcessSeg(hl7defmsg,listNteSegs,msg,SegmentNameHL7.PID);
				}
				ProcessSeg(hl7defmsg,new List<SegmentHL7> { orcSegCur },msg);
				hasObr=false;
			}
			SegmentNameHL7 prevSegName=SegmentNameHL7.ORC;//the last segment of the order that is not a note: it says whose the notes after it are
			for(int i=indexFirstOrc;i<indexFirstZps;i++) {
				SegmentNameHL7 segName=msg.Segments[i].Name;
				switch(segName) {
					case SegmentNameHL7.ORC:
						orcSegCur=msg.Segments[i];
						StartOrder();
						break;
					case SegmentNameHL7.OBR:
						if(hasObr) {//a second test under one ORC: a medlab row has one test, so it is an order of its own with the fields of the same ORC
							StartOrder();
						}
						hasObr=true;
						SaveResult();//what follows is not of the result before it
						ProcessSeg(hl7defmsg,new List<SegmentHL7> { msg.Segments[i] },msg);
						break;
					case SegmentNameHL7.OBX:
						//ProcessOBX will instantiate a new MedLabResult object, one for each repetition of the OBX, ZEF, NTE group
						ProcessSeg(hl7defmsg,new List<SegmentHL7> { msg.Segments[i] },msg);
						break;
					case SegmentNameHL7.NTE:
					case SegmentNameHL7.ZEF:
					case SegmentNameHL7.SPM:
						List<SegmentHL7> listRepeatSegs=new List<SegmentHL7>();
						while(msg.Segments[i].Name==segName) {//ends at the first ZPS at the latest
							listRepeatSegs.Add(msg.Segments[i]);
							i++;
						}
						i--;//the last one of them
						if(segName!=SegmentNameHL7.NTE) {
							ProcessSeg(hl7defmsg,listRepeatSegs,msg);
							break;
						}
						HL7DefSegment segDefNte=GetSegDefForNote(hl7defmsg,prevSegName);
						if(segDefNte!=null) {//do not process the NTE segment if it's not defined
							ProcessNTE(segDefNte,listRepeatSegs,msg);
						}
						continue;
					default:
						continue;//not read, and as if it was not there
				}
				prevSegName=segName;
			}
			//The lab is in the chart with the number all the same (owner, 2026-12-23); staff are told, once for each message (owner, 2026-12-24).  This is before the last order gets its data, so that a message whose
			//orders are all there has had its alert, also when a reading was stopped at any place (the service or the database gone).
			if(_patCur!=null && _isPatByNumber) {
				string difference=MedLabPatientCheck.GetDifference(MedLabPatientCheck.Read(pidSegCur.ToString()),_patCur);
				_isAnotherPatient=difference!="";
				if(_isAnotherPatient && !_isOneTimeReading && !MedLabs.IsMessageThereAlready(_medLabNumList,_medLabCur)) {
					MedLabPatientCheck.RaiseAlert(_patCur,_medLabNumList[0],difference);
				}
			}
			MedLabs.Update(_medLabCur);
			SaveResult();
			#endregion Process Order Observations
			return _medLabNumList;
		}

		///<summary>Saves the changes to the current result, if there is one.  After this the order has no current result: a file or note that follows is not that result's.</summary>
		private static void SaveResult() {
			if(_medLabResultCur!=null) {
				MedLabResults.Update(_medLabResultCur);
			}
			_medLabResultCur=null;
		}

		///<summary>The definition of the notes after prevSegName.  Where the message definition has none for that place (after an ORC or a SPM) they are the order's, or the result's after a result.</summary>
		private static HL7DefSegment GetSegDefForNote(HL7DefMessage msgDef,SegmentNameHL7 prevSegName) {
			HL7DefSegment segDef=GetSegDefByName(msgDef,SegmentNameHL7.NTE,prevSegName);
			if(segDef!=null) {
				return segDef;
			}
			bool isOfResult=_medLabResultCur!=null && (prevSegName==SegmentNameHL7.OBX || prevSegName==SegmentNameHL7.ZEF);
			return GetSegDefByName(msgDef,SegmentNameHL7.NTE,isOfResult ? SegmentNameHL7.OBX : SegmentNameHL7.OBR);
		}

		///<summary>Does not stop the message: the event log's source can be missing on a computer that is not the HL7 service's, and making it needs an administrator.  IDs only, never a name.</summary>
		private static void WriteLog(string text,EventLogEntryType eventLogEntryType) {
			try {
				EventLog.WriteEntry("MedLabHL7",text,eventLogEntryType);
			}
			catch(Exception ex) when(ex is System.Security.SecurityException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) {
				ex.DoNothing();//the caller still gets the number of files not stored
			}
		}

		private static void SetFileNotStored(string reason) {
			_countFilesNotStored++;
			WriteLog("An embedded file of the MedLab HL7 message was not stored (MedLabNum "+_medLabCur.MedLabNum.ToString()+").  "+reason
				+(string.IsNullOrEmpty(_msgArchiveFilePath) ? "" : "  It is still in the message: "+_msgArchiveFilePath),EventLogEntryType.Warning);
		}

		///<summary>Finds a patient from the information in the PID segment, using the PID segment definition in the enabled HL7 def.
		///Will return null if a patient cannot be found using the information in the PID segment.  If an alternate patient ID is
		///provided and the name and birthdate in the PID segment match the name and birthdate of the patient located,
		///it will be stored in the oidexternal table linked to the patient's PatNum.</summary>
		public static Patient GetPatFromPID(HL7DefSegment pidSegDef,SegmentHL7 pidSeg) {
			//PID.2 should contain the OpenPmsDental PatNum.
			//If there is no patient with PatNum=PID.2, we will attempt to find the value in PID.4 in the oidexternals table IDExternal column
			//with root MedLabv2_3.Patient and type IdentifierType.Patient.
			//The PatNum found in the oidexternals table will only be trusted if the name and birthdate of the pat match the name and birthdate in the msg.
			//If there is no entry in the oidexternals table, we will attempt to match by name and birthdate alone.
			//If a patient is found, an entry will be made in the oidexternals table with IDExternal=PID.4, rootExternal=MedLabv2_3.Patient,
			//IDType=IdentifierType.Patient, and IDInternal=PatNum if one does not already exist.
			//A chart that was merged into another stands for the patient it was merged into, and a deleted one is not found (HL7PatientFinder).
			//Charts merged in a circle: nobody gets the lab, it waits in Medical Labs.
			long patNum=0;
			long patNumFromAlt=0;
			string altPatID="";
			string patLName="";
			string patFName="";
			DateTime birthdate=DateTime.MinValue;
			//Go through fields of PID segment and get patnum, altPatNum, patient name, and birthdate to locate patient
			for(int i=0;i<pidSegDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=pidSegDef.hl7DefFields[i];
				OIDExternal oidCur=null;
				switch(fieldDefCur.FieldName) {
					case "altPatID":
						altPatID=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						if(altPatID=="") {
							continue;
						}
						oidCur=OIDExternals.GetByRootAndExtension(HL7InternalType.MedLabv2_3.ToString()+".Patient",altPatID);
						if(oidCur==null || oidCur.IDType!=IdentifierType.Patient) {
							//not in the oidexternals table or the oidexternal located is not for a patient object, patNumFromAlt will remain 0
							continue;
						}
						patNumFromAlt=oidCur.IDInternal;
						continue;
					case "patBirthdateAge":
						//LabCorp sends the birthdate and age in years, months, and days like yyyyMMdd^YYY^MM^DD
						birthdate=FieldParserMedLab.DateTimeParse(pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					default:
						continue;
					case "pat.nameLFM":
						patLName=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos,0);
						patFName=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1);
						continue;
					case "pat.PatNum":
						try {
							patNum=PIn.Long(pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						}
						catch(Exception ex) {
							ex.DoNothing();
							//do nothing, patNum will remain 0
						}
						continue;
				}
			}
			//We now have patNum, patNumFromAlt, patLName, patFName, and birthdate so locate pat
			Patient patCur=HL7PatientFinder.GetPat(patNum,out HL7ChartProblem problem);//will be null if not found or patNum=0
			if(problem==HL7ChartProblem.MergedInACircle) {
				return null;
			}
			_isPatByNumber=patCur!=null;
			#region Upsert the oidexternals Table
			//insert/update the altPatID and labPatID in the oidexternals table if a patient was found and the patient's name and birthdate match the message
			if(patCur!=null && IsMatchEither(patCur,patNum,patLName,patFName,birthdate)) {
				//the altPatID field was populated in the PID segment (usually PID.4) and the altPatID isn't stored in the oidexternals table as IDExternal
				if(altPatID!="") {
					if(patNumFromAlt==0) { //if the altPatID isn't stored in the oidexternals table as IDExternal, insert
						OIDExternal oidCur=new OIDExternal();
						oidCur.IDType=IdentifierType.Patient;
						oidCur.IDInternal=patCur.PatNum;
						oidCur.rootExternal=HL7InternalType.MedLabv2_3.ToString()+".Patient";
						oidCur.IDExternal=altPatID;
						OIDExternals.Insert(oidCur);
					}
					else if(patCur.PatNum!=patNumFromAlt) { //else if patCur.PatNum is different than the IDInternal stored in the oidexternals table, update
						OIDExternal oidCur=OIDExternals.GetByRootAndExtension(HL7InternalType.MedLabv2_3.ToString()+".Patient",altPatID);
						oidCur.IDInternal=patCur.PatNum;
						OIDExternals.Update(oidCur);
					}
				}
			}
			#endregion Upsert the oidexternals Table
			//patCur is null so try to find a patient from the altPatID (PID.4)
			if(patCur==null && patNumFromAlt>0) {
				patCur=HL7PatientFinder.GetPat(patNumFromAlt,out problem);
				if(problem==HL7ChartProblem.MergedInACircle) {
					return null;
				}
				//We will only trust the altPatID if the name and birthdate of the patient match the name and birthdate in the message.
				if(!IsMatchEither(patCur,patNumFromAlt,patLName,patFName,birthdate)) {
					patCur=null;
				}
			}
			//if we haven't located a patient yet, attempt with name and birthdate
			if(patCur==null && patLName!="" && patFName!="" && birthdate>DateTime.MinValue) {
				List<Patient> listPatsByName=HL7PatientFinder.GetPatsByNameAndBirthday(patLName,patFName,birthdate,out problem);
				if(listPatsByName.Count==1) {//Two patients: neither.  The lab waits without a patient in Medical Labs, where a person attaches it.
					patCur=listPatsByName[0];
				}
			}
			return patCur;
		}

		///<summary>IsMatchNameBirthdate for the patient or, after a merge, for the chart with the number the message has: the laboratory may still use the name of that one.</summary>
		private static bool IsMatchEither(Patient patCur,long patNumInMessage,string lname,string fname,DateTime birthdate) {
			return patCur!=null && (IsMatchNameBirthdate(patCur,lname,fname,birthdate)
				|| (patCur.PatNum!=patNumInMessage && IsMatchNameBirthdate(Patients.GetPat(patNumInMessage),lname,fname,birthdate)));
		}

		///<summary>Compare the first and last name of the patient to the string values.  The string value for lname cannot exceed 25 chars,
		///so we only compare the first 25 chars.  The string value for fname cannot exceed 15 chars, so we only compare the first 15 chars.
		///These limitations are set by LabCorp in their HL7 documentation.  If name and birthdate match, this returns true.  Otherwise false.
		///If patCur is null, returns false.</summary>
		public static bool IsMatchNameBirthdate(Patient patCur,string lname,string fname,DateTime birthdate) {
			if(patCur!=null
				&& patCur.Birthdate.Date==birthdate.Date
				&& patCur.LName.ToLower().PadRight(25).Substring(0,25)==lname.ToLower().PadRight(25).Substring(0,25)
				&& patCur.FName.ToLower().PadRight(15).Substring(0,15)==fname.ToLower().PadRight(15).Substring(0,15)) 
			{
				return true;
			}
			return false;
		}

		///<summary>Returns the segment definion based on the name supplied, and only if it follows the previous segment name supplied.  If prevSegName
		///is Unknown, we'll return the first match by segName only.  If a segment can appear in a message definition more than once and in multiple
		///locations, send in the preceding segment name.  For example, the NTE seg can follow the PID (or optional NK1), OBR, and OBX (or optional ZEF)
		///segments. Returns the definition that immediately follows the previous segment name given. If the segment def follows an optional
		///segment, the prevSegName could be any preceding segment up to and including the first preceding required segment. We'll decrement backward
		///through the segments looking for a predecessor with the prevSegName until we get to the first required (IsOptional=false) segment.</summary>
		public static HL7DefSegment GetSegDefByName(HL7DefMessage msgDef,SegmentNameHL7 segName,SegmentNameHL7 prevSegName) {
			HL7DefSegment segDef=null;
			for(int i=0;i<msgDef.ListHL7DefSegments.Count;i++) {//start with the second segment in the def since the first segment won't have a predecessor
				if(msgDef.ListHL7DefSegments[i].SegmentName!=segName) {
					continue;
				}
				//if prevSegName is Unkown, we don't care about the preceding segment so this segment must appear at most once in the message
				if(prevSegName==SegmentNameHL7.Unknown) {
					segDef=msgDef.ListHL7DefSegments[i];
					break;
				}
				//move backward in the list of segments looking for the nearest preceding, required segment
				for(int j=1;j<i+1;j++) {
					if(msgDef.ListHL7DefSegments[i-j].SegmentName==prevSegName) {
						segDef=msgDef.ListHL7DefSegments[i];
						break;
					}
					//if the nearest preceding, required (IsOptional=false) segment isn't prevSegName, this is not the repetition we're looking for, continue
					if(!msgDef.ListHL7DefSegments[i-j].IsOptional) {
						break;
					}
				}
				if(segDef!=null) {
					break;
				}
			}
			return segDef;
		}

		///<summary>listSegs will only contain more than one segment if the segment repeats.
		///prevSegName is only required when processing NTE segment(s) to determine which level NTE we are processing,
		///either a PID NTE, a OBR NTE, or a OBX NTE.</summary>
		public static void ProcessSeg(HL7DefMessage msgDef,List<SegmentHL7> listSegs,MessageHL7 msg,SegmentNameHL7 prevSegName=SegmentNameHL7.Unknown) {
			//if prevSegName=Unknown, segDefCur will be the first segDef with matching name
			HL7DefSegment segDefCur=GetSegDefByName(msgDef,listSegs[0].Name,prevSegName);
			switch(listSegs[0].Name) {
				case SegmentNameHL7.MSH://required segment
					if(segDefCur==null) {
						throw new Exception("Could not process the MedLab HL7 message.  "
							+"The message definition for this type of message did not contain a MSH segment definition.");
					}
					ProcessMSH(segDefCur,listSegs[0],msg);//listSegs will only contain one segment, the MSH segment
					return;
				case SegmentNameHL7.NK1://optional segment
					//NK1 is currently not processed
					if(segDefCur==null) {//do not process the NK1 segment if it's not defined
						return;
					}
					ProcessNK1(segDefCur,listSegs);//Currently does nothing
					return;
				case SegmentNameHL7.NTE://optional segment
					if(segDefCur==null) {//do not process the NTE segment if it's not defined
						return;
					}
					ProcessNTE(segDefCur,listSegs,msg);
					return;
				case SegmentNameHL7.OBR://required segment
					if(segDefCur==null) {
						throw new Exception("Could not process the MedLab HL7 message.  "
							+"The message definition for this type of message did not contain a OBR segment definition.");
					}
					ProcessOBR(segDefCur,listSegs[0],msg);
					return;
				case SegmentNameHL7.OBX://required segment
					if(segDefCur==null) {
						throw new Exception("Could not process the MedLab HL7 message.  "
							+"The message definition for this type of message did not contain a OBX segment definition.");
					}
					//instantiates a new MedLabResult object and sets the MedLabNum FK to the _medLabCur.MedLabNum
					ProcessOBX(segDefCur,listSegs[0]);//listSegs will only contain one OBX segment, not repeatable and not optional
					return;
				case SegmentNameHL7.ORC://required segment
					if(segDefCur==null) {
						throw new Exception("Could not process the MedLab HL7 message.  "
							+"The message definition for this type of message did not contain a ORC segment definition.");
					}
					ProcessORC(segDefCur,listSegs[0]);
					return;
				case SegmentNameHL7.PID://required segment
					if(segDefCur==null) {
						throw new Exception("Could not process the MedLab HL7 message.  "
							+"The message definition for this type of message did not contain a PID segment definition.");
					}
					ProcessPID(segDefCur,listSegs[0]);//listSegs will only contain one segment, the PID segment
					return;
				case SegmentNameHL7.SPM://optional segment
					if(segDefCur==null) {//do not process the SPM segment if it's not defined
						return;
					}
					ProcessSPM(segDefCur,listSegs);
					return;
				case SegmentNameHL7.ZEF://optional segment, LabCorp proprietary segment, not offical HL7 spec segment
					if(segDefCur==null) {//do not process the ZEF segment if it's not defined
						return;
					}
					ProcessZEF(segDefCur,listSegs);
					return;
				case SegmentNameHL7.ZPS://required segment
					if(segDefCur==null) {
						throw new Exception("Could not process the MedLab HL7 message.  "
							+"The message definition for this type of message did not contain a ZPS segment definition.");
					}
					ProcessZPS(segDefCur,listSegs,msg);
					return;
				default:
					return;
			}
		}

		///<summary>This will insert a new MedLab object and set _medLabCur.</summary>
		public static void ProcessMSH(HL7DefSegment segDef,SegmentHL7 mshSeg,MessageHL7 msg) {
			SaveResult();//of the order before this one
			string firstObrClinicalInfo="";
			if(_medLabCur!=null) {
				//if _medLabCur already exists and we are about to start another ORC/OBR group, save the changes to _medLabCur before instantiating a new one
				MedLabs.Update(_medLabCur);
				firstObrClinicalInfo=_medLabCur.ClinicalInfo;//this is populated with processing the OBR segment of the first OBR in the message
			}
			_medLabCur=new MedLab();
			_medLabCur.ResultStatus=ResultStatus.F;//as FieldParserMedLab.ResultStatusParse, for an order whose OBR ends before its status: 0 is C, corrected
			_medLabCur.FileName=_msgArchiveFilePath;
			_medLabCur.ClinicalInfo=firstObrClinicalInfo;//the clinical information from the first OBR, will be on each report generated by this message
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "messageControlId":
						msg.ControlId=mshSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "sendingApp":
						_medLabCur.SendingApp=mshSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "sendingFacility":
						_medLabCur.SendingFacility=mshSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					default:
						continue;
				}
			}
			_medLabCur.MedLabNum=MedLabs.Insert(_medLabCur);
			_medLabNumList.Add(_medLabCur.MedLabNum);
		}

		///<summary>Not currently processing the NK1 segment.</summary>
		public static void ProcessNK1(HL7DefSegment segDef,List<SegmentHL7> listSegs) {
			return;
		}

		///<summary>The segDef contains the field name that will identify which NTE segment we're processing.  It could be a PID note, an OBR/ORC note,
		///or an OBX note.  The segDef field is named accordingly.</summary>
		public static void ProcessNTE(HL7DefSegment segDef,List<SegmentHL7> listSegs,MessageHL7 msg) {
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "patNote":
						for(int j=0;j<listSegs.Count;j++) {
							if(!string.IsNullOrEmpty(_medLabCur.NotePat)) {
								_medLabCur.NotePat+="\r\n";
							}
							_medLabCur.NotePat+=listSegs[j].GetFieldComponent(fieldDefCur.OrdinalPos);
						}
						continue;
					case "labNote":
						for(int j=0;j<listSegs.Count;j++) {
							if(!string.IsNullOrEmpty(_medLabCur.NoteLab)) {
								_medLabCur.NoteLab+="\r\n";
							}
							_medLabCur.NoteLab+=listSegs[j].GetFieldComponent(fieldDefCur.OrdinalPos);
						}
						continue;
					case "obsNote":
						if(_medLabResultCur==null) {//the order has no result: the note is the order's
							goto case "labNote";
						}
						for(int j=0;j<listSegs.Count;j++) {
							if(!string.IsNullOrEmpty(_medLabResultCur.Note)) {
								_medLabResultCur.Note+="\r\n";
							}
							_medLabResultCur.Note+=listSegs[j].GetFieldComponent(fieldDefCur.OrdinalPos);
						}
						if(_isObsValueNte) {
							_medLabResultCur.ObsValue+=_medLabResultCur.Note;
							_medLabResultCur.Note="";
						}
						continue;
					default:
						continue;
				}
			}
		}

		///<summary></summary>
		public static void ProcessOBR(HL7DefSegment segDef,SegmentHL7 obrSeg,MessageHL7 obrMsg) {
			char subcompChar='&';
			//it is possible they did not send all 4 of the delimiter chars, in which case we will use the default &
			if(obrMsg.Delimiters!=null && obrMsg.Delimiters.Length>3) {
				subcompChar=obrMsg.Delimiters[3];
			}
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				FieldHL7 fieldCur=obrSeg.GetField(fieldDefCur.OrdinalPos);//fieldCur can be null
				if(fieldCur==null) {
					continue;
				}
				switch(fieldDefCur.FieldName) {
					case "clinicalInfo":
						if(_isFirstObr) {
							_medLabCur.ClinicalInfo=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos).Trim();
						}
						continue;
					case "dateTimeCollected":
						_medLabCur.DateTimeCollected=FieldParserMedLab.DateTimeParse(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "dateTimeEntered":
						_medLabCur.DateTimeEntered=FieldParserMedLab.DateTimeParse(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "dateTimeReported":
						_medLabCur.DateTimeReported=FieldParserMedLab.DateTimeParse(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "facilityID":
						string facIdCur=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						if(facIdCur=="") {
							continue;
						}
						if(!_dictFacilityCodeNum.ContainsKey(facIdCur)) {//no ZPS segments with this footnote ID
							continue;
						}
						List<long> facNumList=_dictFacilityCodeNum[facIdCur];//should only be one facility with this footnote ID in this message
						for(int j=0;j<facNumList.Count;j++) {
							MedLabFacAttach medLabAttachCur=new MedLabFacAttach();
							medLabAttachCur.MedLabFacilityNum=facNumList[j];
							medLabAttachCur.MedLabNum=_medLabCur.MedLabNum;
							MedLabFacAttaches.Insert(medLabAttachCur);
						}
						continue;
					case "obsTestID":
						if(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos,2).ToLower()=="l") {
							_medLabCur.ObsTestID=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
							_medLabCur.ObsTestDescript=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1);
						}
						if(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos,5).ToLower()=="ln") {
							_medLabCur.ObsTestLoinc=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos,3);
							_medLabCur.ObsTestLoincText=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos,4);
						}
						continue;
					case "orderingProv":
						if(_medLabCur.OrderingProvNPI==null || _medLabCur.OrderingProvNPI=="") {//may be filled from the ORC segment
							_medLabCur.OrderingProvNPI=FieldParserMedLab.OrderingProvIDParse(fieldCur,"N");
						}
						if(_medLabCur.OrderingProvLocalID==null || _medLabCur.OrderingProvLocalID=="") {//may be filled from the ORC segment
							_medLabCur.OrderingProvLocalID=FieldParserMedLab.OrderingProvIDParse(fieldCur,"L");
						}
						int k=0;
						if(_medLabCur.OrderingProvLName==null || _medLabCur.OrderingProvLName=="") {//may be filled from the ORC segment
							_medLabCur.OrderingProvLName=fieldCur.GetComponentVal(1).Trim();
							while(_medLabCur.OrderingProvLName=="" && k<fieldCur.ListRepeatFields.Count) {//if LName is not present in first repetition check others
								_medLabCur.OrderingProvLName=fieldCur.ListRepeatFields[k].GetComponentVal(1).Trim();
								k++;
							}
						}
						k=0;
						if(_medLabCur.OrderingProvFName==null || _medLabCur.OrderingProvFName=="") {//may be filled from the ORC segment
							_medLabCur.OrderingProvFName=fieldCur.GetComponentVal(2).Trim();
							while(_medLabCur.OrderingProvFName=="" && k<fieldCur.ListRepeatFields.Count) {//if FName is not present in first repetition check others
								_medLabCur.OrderingProvFName=fieldCur.ListRepeatFields[k].GetComponentVal(2).Trim();
								k++;
							}
						}
						#region Locate Provider
						if(_medLabCur.ProvNum!=0) {//may have located the provider from the ORC segment, nothing left to do
							continue;
						}
						_medicaidIdCur=FieldParserMedLab.OrderingProvIDParse(fieldCur,"P");
						List<Provider> listProvs=Providers.GetProvsByNpiOrMedicaidId(_medLabCur.OrderingProvNPI,_medicaidIdCur);
						listProvs.Sort(SortByNpiMedicaidIdMatch);
						if(listProvs.Count>0) {//if a provider with either a matching NPI or Medicaid ID is found, use the first matching prov
							_medLabCur.ProvNum=listProvs[0].ProvNum;
						}
						else {//no provider match based on NPI or MedicaidID
							listProvs=Providers.GetProvsByFLName(_medLabCur.OrderingProvLName,_medLabCur.OrderingProvFName);//must have both LName and FName
							if(listProvs.Count>0) {//use the first provider found with matching LName and FName
								_medLabCur.ProvNum=listProvs[0].ProvNum;
							}
						}
						#endregion Locate Provider
						continue;
					case "parentObsID":
						_medLabCur.ParentObsID=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "parentObsTestID":
						_medLabCur.ParentObsTestID=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "resultStatus":
						_medLabCur.ResultStatus=FieldParserMedLab.ResultStatusParse(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "specimenAction":
						_medLabCur.ActionCode=FieldParserMedLab.ResultActionParse(obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "specimenID":
						if(_medLabCur.SpecimenID!=null && _medLabCur.SpecimenID!="") {//could be filled by value in ORC
							continue;
						}
						_medLabCur.SpecimenID=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "specimenIDAlt":
						_medLabCur.SpecimenIDAlt=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "specimenIDFiller":
						if(_medLabCur.SpecimenIDFiller!=null && _medLabCur.SpecimenIDFiller!="") {//could be filled by value in ORC
							continue;
						}
						_medLabCur.SpecimenIDFiller=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "totalVolume":
						_medLabCur.TotalVolume=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						if(_medLabCur.TotalVolume=="") {
							continue;
						}
						string[] unitsSubComp=obrSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1).Split(new char[] { subcompChar },StringSplitOptions.None);
						if(unitsSubComp==null || unitsSubComp.Length==0 || unitsSubComp[0]=="") {
							_medLabCur.TotalVolume+=" ml";
							continue;
						}
						_medLabCur.TotalVolume+=" "+unitsSubComp[0];
						continue;
					default:
						continue;
				}
			}
			_isFirstObr=false;
			return;
		}

		///<summary>This will insert a new MedLabResult object and set _medLabResultCur.</summary>
		public static void ProcessOBX(HL7DefSegment segDef,SegmentHL7 obxSeg) {
			SaveResult();//if _medLabResultCur already exists and we're about to start another OBX, save the changes to _medLabResultCur before instantiating a new one
			_medLabResultCur=new MedLabResult();
			_medLabResultCur.MedLabNum=_medLabCur.MedLabNum;
			_medLabResultCur.ResultStatus=ResultStatus.F;
			_isObsValueNte=false;
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "obsID":
						_medLabResultCur.ObsID=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						_medLabResultCur.ObsText=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1);
						_medLabResultCur.ObsLoinc=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos,3);
						_medLabResultCur.ObsLoincText=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos,4);
						continue;
					case "obsIDSub":
						_medLabResultCur.ObsIDSub=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "obsValue":
						_medLabResultCur.ObsValue=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						if(_medLabResultCur.ObsValue.ToLower()=="tnp") {
							_medLabResultCur.ObsValue="Test Not Performed";
						}
						DataSubtype dataSubType;
						try {
							dataSubType=(DataSubtype)Enum.Parse(typeof(DataSubtype),obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos,2),true);
						}
						catch(Exception ex){
							ex.DoNothing();
							dataSubType=DataSubtype.Unknown;
						}
						_medLabResultCur.ObsSubType=dataSubType;
						continue;
					case "obsValueType":
						if(obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos).ToLower()=="tx") {//if value type is text (TX) the value will be in attached NTEs
							_isObsValueNte=true;
						}
						continue;
					case "obsUnits":
						if(_medLabResultCur.ObsValue.ToLower()=="test not performed") {//if TNP then we won't bother saving the units
							continue;
						}
						_medLabResultCur.ObsUnits=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						if(obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1).Length>0) {
							if(_medLabResultCur.Note!=null && _medLabResultCur.Note.Length>0) {
								_medLabResultCur.Note+="\r\n";
							}
							_medLabResultCur.Note+="Units full text: "+obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1);
						}
						continue;
					case "obsRefRange":
						_medLabResultCur.ReferenceRange=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "obsAbnormalFlag":
						_medLabResultCur.AbnormalFlag=FieldParserMedLab.AbnormalFlagParse(obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "resultStatus":
						_medLabResultCur.ResultStatus=FieldParserMedLab.ResultStatusParse(obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "dateTimeObs":
						_medLabResultCur.DateTimeObs=FieldParserMedLab.DateTimeParse(obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos));
						continue;
					case "facilityID":
						_medLabResultCur.FacilityID=obxSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					default:
						continue;
				}
			}
			_medLabResultCur.MedLabResultNum=MedLabResults.Insert(_medLabResultCur);
			if(_medLabResultCur.FacilityID=="") {//no facility ID in the OBX segment, can't link to facilities in the ZPS segments
				return;
			}
			if(!_dictFacilityCodeNum.ContainsKey(_medLabResultCur.FacilityID)) {//no facility in the ZPS segments with this facility ID
				return;
			}
			List<long> facNumList=_dictFacilityCodeNum[_medLabResultCur.FacilityID];//should only be one facility in the ZPS segments with this ID
			for(int i=0;i<facNumList.Count;i++) {
				MedLabFacAttach medLabAttachCur=new MedLabFacAttach();
				medLabAttachCur.MedLabFacilityNum=facNumList[i];
				medLabAttachCur.MedLabResultNum=_medLabResultCur.MedLabResultNum;
				MedLabFacAttaches.Insert(medLabAttachCur);
			}
		}

		///<summary></summary>
		public static void ProcessORC(HL7DefSegment segDef,SegmentHL7 orcSeg) {
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "orderingProv":
						FieldHL7 fieldCur=orcSeg.GetField(fieldDefCur.OrdinalPos);//fieldCur can be null
						if(fieldCur==null) {
							continue;
						}
						_medLabCur.OrderingProvNPI=FieldParserMedLab.OrderingProvIDParse(fieldCur,"N");
						_medLabCur.OrderingProvLocalID=FieldParserMedLab.OrderingProvIDParse(fieldCur,"L");
						_medLabCur.OrderingProvLName=fieldCur.GetComponentVal(1).Trim();
						_medLabCur.OrderingProvFName=fieldCur.GetComponentVal(2).Trim();
						int j=0;
						while(_medLabCur.OrderingProvLName=="" && j<fieldCur.ListRepeatFields.Count) {//if LName is not present in first repetition, check others
							_medLabCur.OrderingProvLName=fieldCur.ListRepeatFields[j].GetComponentVal(1).Trim();
							j++;
						}
						j=0;
						while(_medLabCur.OrderingProvFName=="" && j<fieldCur.ListRepeatFields.Count) {//if FName is not present in first repetition, check others
							_medLabCur.OrderingProvFName=fieldCur.ListRepeatFields[j].GetComponentVal(2).Trim();
							j++;
						}
						#region Locate Provider
						_medicaidIdCur=FieldParserMedLab.OrderingProvIDParse(fieldCur,"P");
						List<Provider> listProvs=Providers.GetProvsByNpiOrMedicaidId(_medLabCur.OrderingProvNPI,_medicaidIdCur);
						listProvs.Sort(SortByNpiMedicaidIdMatch);
						if(listProvs.Count>0) {//if a provider with either a matching NPI or Medicaid ID is found, use the first matching prov
							_medLabCur.ProvNum=listProvs[0].ProvNum;
							continue;
						}
						//no provider match based on NPI or MedicaidID
						listProvs=Providers.GetProvsByFLName(_medLabCur.OrderingProvLName,_medLabCur.OrderingProvFName);//must have both LName and FName
						if(listProvs.Count>0) {//use the first provider found with matching LName and FName
							_medLabCur.ProvNum=listProvs[0].ProvNum;
						}
						#endregion Locate Provider
						continue;
					case "specimenID":
						if(_medLabCur.SpecimenID!=null && _medLabCur.SpecimenID!="") {//could be filled in by value in OBR
							continue;
						}
						_medLabCur.SpecimenID=orcSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "specimenIDFiller":
						if(_medLabCur.SpecimenIDFiller!=null && _medLabCur.SpecimenIDFiller!="") {//could be filled in by value in OBR
							continue;
						}
						_medLabCur.SpecimenIDFiller=orcSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					default:
						continue;
				}
			}
			return;
		}

		///<summary>Sets values on _medLabCur based on the PID segment fields.  Also sets medlab.OriginalPIDSegment to the full PID segment.</summary>
		public static void ProcessPID(HL7DefSegment segDef,SegmentHL7 pidSeg) {
			_medLabCur.OriginalPIDSegment=pidSeg.ToString();
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "accountNum":
						_medLabCur.PatAccountNum=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						string fastingStr=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos,6);
						//if the component is blank or has a value other than "Y" or "N", the PatFasting field will be 0 - Unknown
						if(!string.IsNullOrEmpty(fastingStr)) {
							fastingStr=fastingStr.ToLower().Substring(0,1);
							if(fastingStr=="y") {
								_medLabCur.PatFasting=YN.Yes;
							}
							else if(fastingStr=="n") {
								_medLabCur.PatFasting=YN.No;
							}
						}
						continue;
					case "altPatID":
						_medLabCur.PatIDAlt=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "labPatID":
						_medLabCur.PatIDLab=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos);
						continue;
					case "pat.nameLFM":
						//not currently using this to update any db fields, only used to validate the correct patient was selected
						continue;
					case "pat.PatNum":
						if(_patCur!=null) {
							//If a patient was not located, the MedLab object will have a 0 for PatNum.
							//We will be able to generate a list of all 'unattached' MedLab objects so the user can manually select the correct patient.
							_medLabCur.PatNum=_patCur.PatNum;
						}
						continue;
					case "patBirthdateAge":
						//the birthday field for MedLab is birthdate^age in years^age months^age days.
						//The year component is left padded with 0's to three digits, the month and day components are left padded with 0's to two digits.
						//If the year, age, or month components don't exist or are blank, the default will be to 
						//Example: 19811213^033^02^19
						FieldHL7 fieldCur=pidSeg.GetField(fieldDefCur.OrdinalPos);
						if(fieldCur==null || fieldCur.Components.Count<4) {//if there aren't even 4 components (3 ^'s) in the field, don't set the age
							continue;
						}
						_medLabCur.PatAge=pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos,1).PadLeft(3,'0')+"/"
							+pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos,2).PadLeft(2,'0')+"/"
							+pidSeg.GetFieldComponent(fieldDefCur.OrdinalPos,3).PadLeft(2,'0');
						continue;
					default:
						continue;
				}
			}
			return;
		}

		///<summary></summary>
		public static void ProcessSPM(HL7DefSegment segDef,List<SegmentHL7> listSegs) {
			int specIdIndex=-1;
			int specDescIndex=-1;
			int dateTSpecIndex=-1;
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {//get indexes for fields from the segment def
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "specimenID":
						specIdIndex=fieldDefCur.OrdinalPos;
						continue;
					case "specimenDescript":
						specDescIndex=fieldDefCur.OrdinalPos;
						continue;
					case "dateTimeSpecimen":
						dateTSpecIndex=fieldDefCur.OrdinalPos;
						continue;
					default:
						continue;
				}
			}
			for(int i=0;i<listSegs.Count;i++) {
				MedLabSpecimen specimenCur=new MedLabSpecimen();
				specimenCur.MedLabNum=_medLabCur.MedLabNum;
				if(specIdIndex>=0) {
					specimenCur.SpecimenID=listSegs[i].GetFieldComponent(specIdIndex);
				}
				if(specDescIndex>=0) {
					specimenCur.SpecimenDescript=listSegs[i].GetFieldComponent(specDescIndex);
				}
				if(dateTSpecIndex>=0) {
					specimenCur.DateTimeCollected=FieldParserMedLab.DateTimeParse(listSegs[i].GetFieldComponent(dateTSpecIndex));
				}
				MedLabSpecimens.Insert(specimenCur);
			}
			return;
		}

		///<summary>Appends all base64 fields from all repetitions of the ZEF segments in this repetition of the observation result group into a single
		///base64 text version of the PDF.  Then converts the base64 string into a PDF file and stores it in the patients image folder.  This will use
		///the image category stored in the def, or if not set in the def it will use the first image category in the list.  An entry is then made in
		///the document table and the DocNum for the imported PDF is stored in the MedLabResult.DocNum field.
		///A file of an order without a result gets a MedLabResult row of its own (InsertResultForFile).  One that is no PDF, or damaged, is not stored, but counted (SetFileNotStored); when the message is not archived,
		///which it is not with images kept in the database, it is kept all the same, as a .bin document or the text of its segments: it would be the last copy.</summary>
		public static void ProcessZEF(HL7DefSegment segDef,List<SegmentHL7> listSegs) {
			string textSegs=string.Join("\r\n",listSegs.Select(x => x.ToString()));//as they came
			//first make sure the list of segments is complete by ordering them by sequence number, ZEF.1, and making sure there are no gaps in the sequence
			int sequenceNumIndex=-1;
			int base64TextIndex=-1;
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {
				if(segDef.hl7DefFields[i].FieldName=="sequenceNum") {
					sequenceNumIndex=segDef.hl7DefFields[i].OrdinalPos;
					continue;
				}
				if(segDef.hl7DefFields[i].FieldName=="base64File") {
					base64TextIndex=segDef.hl7DefFields[i].OrdinalPos;
					continue;
				}
			}
			if(listSegs.Count>1 && sequenceNumIndex<0) {//cannot determine the order of the segs without a sequenceNum field, so don't process the ZEFs
				KeepDamagedFile(textSegs,"The ZEF segment definition in the enabled MedLab HL7 definition does not contain a sequenceNum field, so the ZEF segments cannot be ordered.");
				return;
			}
			if(base64TextIndex<0) {//cannot process the ZEF segs if there is no base64File field to process
				KeepDamagedFile(textSegs,"The ZEF segment definition in the enabled MedLab HL7 definition does not contain a base64File field.");
				return;
			}
			foreach(SegmentHL7 seg in listSegs) {
				seg.SequenceNumIndex=sequenceNumIndex;
				//the seq num is a field in the seg that we attempt to parse to an int, but parsing may fail and the seq num will be -1
				if(listSegs.Count>1 && seg.SequenceNum<0) {
					KeepDamagedFile(textSegs,"A ZEF segment had a sequence number that was invalid or not present.");
					return;
				}
			}
			if(listSegs.Count>1) {//only sort the segs and validate the sequential order of the sequence numbers if there are more than one ZEF segment
				listSegs.Sort(SortSegsBySeqNum);//sort the segments by sequence number
			}
			//Loop through ZEF segments and make sure the sequence numbers are sequential, no segments are missing
			//Append all repetitions together into a single base64 text string to generate the PDF from
			StringBuilder sb=new StringBuilder();
			for(int i=0;i<listSegs.Count;i++) {
				sb.Append(listSegs[i].GetFieldComponent(base64TextIndex));
				if(i==0) {
					continue;
				}
				//If only one ZEF segment the following if statement won't run
				if(listSegs[i].SequenceNum!=listSegs[i-1].SequenceNum+1) {//i>=1, so index i-1 is guaranteed to exist
					//if the current sequence number is not the previous sequence number plus 1, there must be a missing ZEF segment
					KeepDamagedFile(textSegs,"The message was missing ZEF segment(s) based on missing sequence numbers.");
					return;
				}
			}
			//If we reach this point, the segments were ordered and no sequence numbers were missing and the base64 text has been appended
			//to the string builder sb, now convert to a PDF and save.
			byte[] byteArray=null;
			try {
				byteArray=Convert.FromBase64String(sb.ToString());
			}
			catch(FormatException ex) {
				ex.DoNothing();//stays null, which is no PDF
			}
			if(byteArray==null) {
				KeepDamagedFile(textSegs,"Its base64 text cannot be decoded.");
				return;
			}
			if(DxcPdfAttachment.HasPdfHeader(byteArray)) {
				StoreFile(byteArray,".pdf");
				return;
			}
			//By its content it is no PDF: a picture, for example, would be stored as a .pdf nobody can open.
			if(!string.IsNullOrEmpty(_msgArchiveFilePath)) {
				SetFileNotStored("It is not a PDF.");
				return;
			}
			LogLastCopy(StoreFile(byteArray,".bin"),"is not a PDF.  The message is not archived, so it was kept as it came.");
		}

		///<summary>A file that cannot be put together.  The message has it, or, when that is not archived, a document with its segments.</summary>
		private static void KeepDamagedFile(string textSegs,string reason) {
			if(!string.IsNullOrEmpty(_msgArchiveFilePath)) {
				SetFileNotStored(reason);
				return;
			}
			LogLastCopy(StoreFile(Encoding.UTF8.GetBytes(textSegs),".txt"),"could not be put together.  The message is not archived, so its segments were kept as text.  "+reason);
		}

		///<summary>In the Audit Trail, numbers only.</summary>
		private static void LogLastCopy(long docNum,string what) {
			if(docNum==0) {//could not be stored either, which is logged and counted
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ImageCreate,_patCur==null ? 0 : _patCur.PatNum,"A file in a medical lab message "+what+"  MedLabNum "+_medLabCur.MedLabNum.ToString()
				+", DocNum "+docNum.ToString()+".",LogSources.HL7);
		}

		///<summary>Makes the document of an embedded file and links it to its result.  Returns its DocNum, or 0 when it could not be stored, which is counted.</summary>
		private static long StoreFile(byte[] byteArray,string extension) {
			//If storing images in the db, save the base64 PDF in the document table with PatNum=0 if no pat was found or PatNum=_patCur.PatNum if found.
			//Save PDF in the image folder in the MedLabEmbeddedFiles directory or in the document table if storing images in the db
			//If a pat has been located, move the embedded PDF into the pat's image folder or assign document.PatNum=PatCur.PatNum if storing images in db
			//If a pat has not been located, move the PDF into the MedLabEmbeddedFiles\Unassigned dir or leave document.PatNum=0 if storing images in db
			Document doc=new Document();
			doc.FileName=extension;
			doc.ImgType=ImageType.Document;
			doc.DateCreated=DateTime.Now;
			doc.DocCategory=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum;//put it in the first category
			if(_defCur.LabResultImageCat>0 && !Defs.GetHidden(DefCat.ImageCats,_defCur.LabResultImageCat)) {//if category is set for the def and not hidden since, use that image category
				doc.DocCategory=_defCur.LabResultImageCat;
			}
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {//saving to db
				try {
					doc.RawBase64=ImagesInDatabase.ToRawBase64Document(byteArray);
				}
				catch(ImageInDatabaseException ex) {
					SetFileNotStored(ex.Message);
					return 0;
				}
				if(_patCur==null) {
					//doc.PatNum will be 0 until the user manually attaches to a patient
					doc.DocNum=Documents.Insert(doc);//filename will remain the extension until the user manually attaches to a patient
				}
				else {
					doc.PatNum=_patCur.PatNum;
					doc.DocNum=Documents.Insert(doc,_patCur);//this assigns a filename and saves to db
				}
			}
			else {//Using AtoZ folder (or Cloud)--------------------------------------------------------------------
				string embeddedFile="";
				try {
					embeddedFile=ODFileUtils.CreateRandomFile(GetEmbeddedFilesFolder(),extension);
					File.WriteAllBytes(embeddedFile,byteArray);
					if(_patCur==null) {
						doc.FileName=Path.GetFileName(embeddedFile);
						if(CloudStorage.IsCloudStorage) {//Medical Lab Edit looks for it there; it was only in this computer's temporary folder
							CloudStorage.Upload(ODFileUtils.CombinePaths(ImageStore.GetPreferredAtoZpath(),"MedLabEmbeddedFiles",'/'),doc.FileName,byteArray,hasExceptions:true);
							File.Delete(embeddedFile);
						}
						doc.DocNum=Documents.Insert(doc);//PatNum will be 0, this will indicate that we should look in the MedLabEmbeddedFiles folder for the PDF
					}
					else {
						//This will upload to Dropbox from the temp file created above if using dropbox.
						doc=ImageStore.Import(embeddedFile,doc.DocCategory,_patCur);
						try {
							File.Delete(embeddedFile);//Clean up the temp file, only one copy will exist in the patient's image folder
						}
						catch(Exception ex) {
							ex.DoNothing();
							//do nothing, file could be in use or there is not sufficient permissions, just leave it in the image folder as unassigned
						}
					}
				}
				catch(Exception ex) {
					Documents.Delete(doc);//delete the doc since the MedLabResult will not be pointing to it
					//The file may exist in the MedLabEmbeddedFiles directory, but no OD object will be referencing it.  It would have to be recreated from the
					//HL7 message or manually imported into the patient's image folder.
					SetFileNotStored("Error saving it ("+ex.GetType().Name+").  The file located here "+embeddedFile+" will need to be manually imported into the correct patient's image folder.");
					return 0;
				}
			}
			if(_medLabResultCur!=null && _medLabResultCur.DocNum==0) {
				_medLabResultCur.DocNum=doc.DocNum;
				return doc.DocNum;
			}
			InsertResultForFile(doc.DocNum);
			return doc.DocNum;
		}

		///<summary>For a file of an order without a result, or whose result has a file already: a row of its own under the order, by which Edit MedLab moves and deletes the file.  Nobody sees a line for it
		///(MedLabFacilities.GetFacilityList leaves it out).</summary>
		private static void InsertResultForFile(long docNum) {
			MedLabResult medLabResult=new MedLabResult();
			medLabResult.MedLabNum=_medLabCur.MedLabNum;
			medLabResult.ObsID="";
			medLabResult.ObsText="";
			medLabResult.ObsLoinc="";
			medLabResult.ObsLoincText="";
			medLabResult.ObsIDSub="";
			medLabResult.ObsValue="";
			medLabResult.ObsSubType=DataSubtype.PDF;
			medLabResult.ObsUnits="";
			medLabResult.ReferenceRange="";
			medLabResult.AbnormalFlag=AbnormalFlag.None;
			medLabResult.ResultStatus=ResultStatus.F;
			medLabResult.FacilityID="";
			medLabResult.DocNum=docNum;
			medLabResult.Note="";
			MedLabResults.Insert(medLabResult);
		}

		///<summary>The file of a lab without a patient, once its document is deleted.  False when it could not be deleted.</summary>
		public static bool DeleteEmbeddedFile(string fileName) {
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase || !PathInside.IsFileName(fileName) || Path.GetFileNameWithoutExtension(fileName)=="") {
				return true;//no file of its own, or not in this folder
			}
			try {
				string path=FileAtoZ.CombinePaths(ImageStore.GetPreferredAtoZpath(),"MedLabEmbeddedFiles",fileName);
				if(FileAtoZ.Exists(path)) {
					FileAtoZ.Delete(path);
				}
				return true;
			}
			catch(Exception ex) {//of the file system, or any of the cloud storage
				ex.DoNothing();//the caller counts it
				return false;
			}
		}

		///<summary>Where the PDF of a lab result is written: MedLabEmbeddedFiles in the image folder, made when it is missing, which is where Edit MedLab looks for the PDF of a lab no patient was found for. With cloud storage a temporary folder.</summary>
		public static string GetEmbeddedFilesFolder() {
			if(PrefC.AtoZfolderUsed!=DataStorageType.LocalAtoZ) {
				return PrefC.GetTempFolderPath();
			}
			string folder=ODFileUtils.CombinePaths(ImageStore.GetPreferredAtoZpath(),"MedLabEmbeddedFiles");
			if(!Directory.Exists(folder)) {
				Directory.CreateDirectory(folder);
			}
			return folder;
		}

		///<summary>Inserts any MedLabFacility objects not in the database.  Creates a dictionary linking the facilityIDs to a list of MedLabFacilityNums.
		///For each MedLab and MedLabResult in the message, OBR.24 and OBX.15, respectively, will contain the facilityID for the facility where the lab
		///was performed.  Using the facilityID, the orders and results will be attached to facilities via entries in the MedLabAttach table.</summary>
		public static void ProcessZPS(HL7DefSegment segDef,List<SegmentHL7> listSegs,MessageHL7 msg) {
			_dictFacilityCodeNum=new Dictionary<string,List<long>>();
			int facIdIndex=-1;
			int facNameIndex=-1;
			int facAddrIndex=-1;
			int facPhIndex=-1;
			int facDirIndex=-1;
			for(int i=0;i<segDef.hl7DefFields.Count;i++) {//get indexes for fields from the segment def
				HL7DefField fieldDefCur=segDef.hl7DefFields[i];
				switch(fieldDefCur.FieldName) {
					case "facilityID":
						facIdIndex=fieldDefCur.OrdinalPos;
						continue;
					case "facilityName":
						facNameIndex=fieldDefCur.OrdinalPos;
						continue;
					case "facilityAddress":
						facAddrIndex=fieldDefCur.OrdinalPos;
						continue;
					case "facilityPhone":
						facPhIndex=fieldDefCur.OrdinalPos;
						continue;
					case "facilityDirector":
						facDirIndex=fieldDefCur.OrdinalPos;
						continue;
					default:
						continue;
				}
			}
			if(facIdIndex<0 || facNameIndex<0 || facAddrIndex<0) {
				WriteLog("The MedLab HL7 definition does not contain a field definition for facilityID, facilityName, or "
					+"facilityAddress with a valid item order.  There will not be any MedLabFacility objects created and linked to the MedLabResult objects.",
					EventLogEntryType.Warning);
				return;
			}
			for(int i=0;i<listSegs.Count;i++) {
				MedLabFacility facilityCur=new MedLabFacility();
				facilityCur.FacilityName=listSegs[i].GetFieldComponent(facNameIndex);
				if(facAddrIndex>=0) {
					facilityCur.Address=listSegs[i].GetFieldComponent(facAddrIndex,0);
					facilityCur.City=listSegs[i].GetFieldComponent(facAddrIndex,2);
					facilityCur.State=listSegs[i].GetFieldComponent(facAddrIndex,3);
					facilityCur.Zip=listSegs[i].GetFieldComponent(facAddrIndex,4);
				}
				if(facPhIndex>=0) {
					facilityCur.Phone=listSegs[i].GetFieldComponent(facPhIndex);
				}
				if(facDirIndex>=0) {
					facilityCur.DirectorTitle=listSegs[i].GetFieldComponent(facDirIndex,0);
					facilityCur.DirectorLName=listSegs[i].GetFieldComponent(facDirIndex,1);
					facilityCur.DirectorFName=listSegs[i].GetFieldComponent(facDirIndex,2);
				}
				facilityCur.MedLabFacilityNum=MedLabFacilities.InsertIfNotInDb(facilityCur);
				string segFacId=listSegs[i].GetFieldComponent(facIdIndex);
				if(!_dictFacilityCodeNum.ContainsKey(segFacId)) {//if the footnote id doesn't exist in the dictionary, add it and the MedLabFacilityNum value
					_dictFacilityCodeNum.Add(segFacId,new List<long>() { facilityCur.MedLabFacilityNum });
					continue;
				}
				if(!_dictFacilityCodeNum[segFacId].Contains(facilityCur.MedLabFacilityNum)) {//if the id is not linked to this facilitynum, add it to the list
					_dictFacilityCodeNum[segFacId].Add(facilityCur.MedLabFacilityNum);
				}
				//dictionary contains the footnote id key and the list value for that key contains this MedLabFacilityNum
			}
			return;
		}

		///<summary>Sort by the sequence num located in the field at index _sequenceNumIndex.</summary>
		public static int SortSegsBySeqNum(SegmentHL7 segX,SegmentHL7 segY) {
			return segX.SequenceNum.CompareTo(segY.SequenceNum);
		}

		///<summary>A prov with both NPI and Medicaid ID matching those in the message will come before a prov with only one ID matching.  Those with only
		///NPI matching will come before those with only Medicaid ID matching.  The provs compared should have at least one matching ID.  If there are
		///multiple provs with the same matching IDs, those with matching LName and FName will come before those with matching LName only which will come
		///before those with no name match.</summary>
		public static int SortByNpiMedicaidIdMatch(Provider provX,Provider provY) {
			int pXVal=0;
			int pYVal=0;
			//matching NPI is +2, matching MedicaidId is +1, if both match the value will be 3
			if(provX.NationalProvID!="" && provX.NationalProvID.Trim().ToLower()==_medLabCur.OrderingProvNPI.ToLower()) {
				pXVal+=2;
			}
			if(provX.MedicaidID!="" && provX.MedicaidID.Trim().ToLower()==_medicaidIdCur.ToLower()) {
				pXVal+=1;
			}
			if(provY.NationalProvID!="" && provY.NationalProvID.Trim().ToLower()==_medLabCur.OrderingProvNPI.ToLower()) {
				pYVal+=2;
			}
			if(provY.MedicaidID!="" && provY.MedicaidID.Trim().ToLower()==_medicaidIdCur.ToLower()) {
				pYVal+=1;
			}
			//prov with the greatest value comes first
			if(pXVal>pYVal) {
				return -1;
			}
			if(pYVal>pXVal) {
				return 1;
			}
			//if values are the same based on matching NPI and Medicaid ID, compare LName and FName
			//Matching LName and FName +2, Matching LName only +1, LName is not a match +0 (FName match only +0)
			if(provX.LName.Trim().ToLower()==_medLabCur.OrderingProvLName.ToLower()) {
				pXVal+=1;
				if(provX.FName.Trim().ToLower()==_medLabCur.OrderingProvFName.ToLower()) {
					pXVal+=1;
				}
			}
			if(provY.LName.Trim().ToLower()==_medLabCur.OrderingProvLName.ToLower()) {
				pYVal+=1;
				if(provY.FName.Trim().ToLower()==_medLabCur.OrderingProvFName.ToLower()) {
					pYVal+=1;
				}
			}
			//prov with the greatest value comes first
			if(pXVal>pYVal) {
				return -1;
			}
			if(pYVal>pXVal) {
				return 1;
			}
			//values must be the same
			return 0;
		}

	}
}
