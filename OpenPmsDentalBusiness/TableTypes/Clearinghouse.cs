using System;
using System.Collections;
using System.ComponentModel;

namespace OpenPmsDentalBusiness{

	///<summary>Since we can send e-claims to multiple clearinghouses, this table keeps track of each clearinghouse.  Will eventually be used for individual carriers as well if they accept </summary>
	[Serializable()]
	[CrudTable(IsSynchable=true)]
	public class Clearinghouse:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long ClearinghouseNum;
		///<summary>Description of this clearinghouse</summary>
		public string Description;
		///<summary>The path to export the X12 file to. \ is now optional.  Can be overridden by clinic-level clearinghouses.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string ExportPath;
		///<summary>A list of all payors which should have claims sent to this clearinghouse. Comma delimited with no spaces.  Not necessary if IsDefault.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string Payors;
		///<summary>Enum:ElectronicClaimFormat The format of the file that gets sent electronically.</summary>
		public ElectronicClaimFormat Eformat;
		///<summary>Sender ID Qualifier. Usually ZZ, sometimes 30. Seven other values are allowed as specified in X12 document, but probably never used.</summary>
		public string ISA05;
		///<summary>Used in ISA06, GS02, 1000A NM1, and 1000A PER.  If blank, the practice is the sender: the TIN of the
		///practice's billing provider (X12-SENDER, docs/port-notes/X12-SENDER.md). Can be overridden by clinic-level clearinghouses.</summary>
		public string SenderTIN {
			get { return GetIfKnown(_senderTIN,nameof(SenderTIN)); }
			set { _senderTIN=value; }
		}
		[ColumnField(nameof(SenderTIN))]
		private string _senderTIN;
		///<summary>Receiver ID Qualifier.  Usually ZZ, sometimes 30. Seven other values are allowed as specified in X12 document, but probably never used.</summary>
		public string ISA07;
		///<summary>Receiver ID. Also used in GS03. Provided by clearinghouse. Examples: BCBSGA or 0135WCH00(webMD)</summary>
		public string ISA08;
		///<summary>"P" for Production or "T" for Test.</summary>
		public string ISA15;
		///<summary>Password is usually combined with the login ID for user validation.  Can be overridden by clinic-level clearinghouses.</summary>
		public string Password {
			get { return GetIfKnown(_password,nameof(Password)); }
			set { _password=value; }
		}
		[ColumnField(nameof(Password))]
		private string _password;
		///<summary>The path that all incoming response files will be saved to. \ is now optional.
		///Can be overridden by clinic-level clearinghouses.</summary>
		public string ResponsePath;
		///<summary>Enum:EclaimsCommBridge  One of the included hard-coded communications bridges.  Or none to just create the claim files without uploading.</summary>
		public EclaimsCommBridge CommBridge {
			get { return GetIfKnown(_commBridge,nameof(CommBridge)); }
			set { _commBridge=value; }
		}
		[ColumnField(nameof(CommBridge))]
		private EclaimsCommBridge _commBridge;
		///<summary>If applicable, this is the name of the client program to launch.  It is even used by the hard-coded comm bridges,
		///because the user may have changed the installation directory or exe name.  Can be overridden by clinic-level clearinghouses.</summary>
		public string ClientProgram {
			get { return GetIfKnown(_clientProgram,nameof(ClientProgram)); }
			set { _clientProgram=value; }
		}
		[ColumnField(nameof(ClientProgram))]
		private string _clientProgram;
		///<summary>Each clearinghouse increments their batch numbers by one each time a claim file is sent.  User never sees this number.  Maxes out at 999, then loops back to 1.  This field must NOT be cached and must be ignored in the code except where it explicitly retrieves it from the db.  Defaults to 0 for brand new clearinghouses, which causes the first batch to go out as #1.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.ExcludeFromUpdate)]
		public int LastBatchNumber {
			get { return GetIfKnown(_lastBatchNumber,nameof(LastBatchNumber)); }
			set { _lastBatchNumber=value; }
		}
		[ColumnField(nameof(LastBatchNumber))]
		private int _lastBatchNumber;
		///<summary>Was not used.  1,2,3,or 4. The port that the modem is connected to if applicable. Always uses 9600 baud and standard settings. Will crash if port or modem not valid.</summary>
		public byte ModemPort {
			get { return GetIfKnown(_modemPort,nameof(ModemPort)); }
			set { _modemPort=value; }
		}
		[ColumnField(nameof(ModemPort))]
		private byte _modemPort;
		///<summary>A clearinghouse usually has a login ID that is used with the password in order to access the remote server.
		///This value is not usualy used within the actual claim.  Can be overridden by clinic-level clearinghouses.</summary>
		public string LoginID {
			get { return GetIfKnown(_loginID,nameof(LoginID)); }
			set { _loginID=value; }
		}
		[ColumnField(nameof(LoginID))]
		private string _loginID;
		///<summary>Used in 1000A NM1 and 1000A PER.  But if SenderTIN is blank, then the practice title is used instead
		///(X12-SENDER). Can be overridden by clinic-level clearinghouses.</summary>
		public string SenderName;
		///<summary>Used in 1000A PER.  But if SenderTIN is blank, then the practice's telephone is used instead (X12-SENDER).  10 digit phone is required by WebMD and is 
		///universally assumed, so for now, this must be either blank or 10 digits.  Can be overridden by clinic-level clearinghouses.</summary>
		public string SenderTelephone;
		///<summary>Usually the same as ISA08, but at least one clearinghouse uses a different number here.</summary>
		public string GS03;
		///<summary>Authorization information. Almost always blank. Used for Denti-Cal.</summary>
		public string ISA02 {
			get { return GetIfKnown(_iSA02,nameof(ISA02)); }
			set { _iSA02=value; }
		}
		[ColumnField(nameof(ISA02))]
		private string _iSA02;
		///<summary>Security information. Almost always blank. Used for Denti-Cal.</summary>
		public string ISA04 {
			get { return GetIfKnown(_iSA04,nameof(ISA04)); }
			set { _iSA04=value; }
		}
		[ColumnField(nameof(ISA04))]
		private string _iSA04;
		///<summary>X12 component element separator. Two digit hexadecimal string representing an ASCII character or blank. Usually blank, implying 3A which represents ':'. For Denti-Cal, hexadecimal value 22 must be used, corresponding to '"'.</summary>
		public string ISA16;
		///<summary>X12 data element separator. Two digit hexadecimal string representing an ASCII character or blank. Usually blank, implying 2A which represents '*'. For Denti-Cal, hexadecimal value 1D must be used, corresponding to the "group separator" character which has no visual representation.</summary>
		public string SeparatorData;
		///<summary>X12 segment terminator. Two digit hexadecimal string representing an ASCII character or blank. Usually blank, implying 7E which represents '~'. For Denti-Cal, hexadecimal value 1C must be used, corresponding to the "file separator" character which has no visual representation.</summary>
		public string SeparatorSegment;
		///<summary>FK to clinic.ClinicNum.  ClinicNum=0 for HQ.</summary>
		public long ClinicNum;
		///<summary>FK to clearinghouse.ClearingHouseNum.  Never 0.  Points to the HQ copy of this clearinghouse.
		///If this copy is the HQ copy, then HqClearinghouseNum=ClearinghouseNum.</summary>
		public long HqClearinghouseNum;
		///<summary>Enum:EraBehaviors EraBehaviors.DownloadAndReceive by default.  This flag is implemented individually within each clearinghouse.  Can be overridden by clinic-level clearinghouses.</summary>
		public EraBehaviors IsEraDownloadAllowed;
		///<summary>True by default.  This flag is implemented individually within each clearinghouse.  Can be overridden by clinic-level clearinghouses.</summary>
		public bool IsClaimExportAllowed;
		///<summary>Currently only used for DentalXChange's attachment service. This indicates that the user has set up the attachment service and would like to use it in Open Dental.</summary>
		public bool IsAttachmentSendAllowed;
		/// <summary>A unique identifier provided by the clearinghouse to identify the practice in their system. This is separate from the issue of clinics, where we already enforce only one clinic per clearinghouse. Example: DentalXChange XConnect API key.</summary>
		public string LocationID {
			get { return GetIfKnown(_locationID,nameof(LocationID)); }
			set { _locationID=value; }
		}
		[ColumnField(nameof(LocationID))]
		private string _locationID;
		///<summary>Added in Open Dental 25.2: turns on DentalXChange XConnect claim validation for this clearinghouse. Column only until the
		///XConnect validation item is ported.</summary>
		public bool EnableXConnect {
			get { return GetIfKnown(_enableXConnect,nameof(EnableXConnect)); }
			set { _enableXConnect=value; }
		}
		[ColumnField(nameof(EnableXConnect))]
		private bool _enableXConnect;
		///<summary>Not a column: the partner identity that came with this row's sign-in (Eclaims.LegacyRequests.WithSignIn); null for a row that is as stored: then the program's setting counts.</summary>
		internal VendorDirect.DentalXChange.DxcPartnerIdentity PartnerOfSignIn;

		public Clearinghouse() {

		}

		///<summary></summary>
		///<summary>Whether the row came with this column, for one of the columns that throw when they are read without it: false for a sign-in or a setting that only the operation of a send or a request
		///gives.</summary>
		public bool IsKnown(string column) {
			return !Api.Rows.ApiLeftOut.IsNotKnown(this,column);
		}

		public Clearinghouse Copy() {
			return (Clearinghouse)this.MemberwiseClone();
		}

	}

	///<summary>Sets behavior for importing and receiving ERA benefits and associated claims and claim procedures.</summary>
	public enum EraBehaviors {
		///<summary>0 - Do not download ERAs/EOBs</summary>
		[Description("Do Not Download ERAs")]
		None,
		///<summary>1 - Download ERAs/EOBs, but do not mark claims and claim procedures as 'Received'.</summary>
		[Description("Download ERAs, Do Not Auto Receive")]
		DownloadDoNotReceive,
		///<summary>2 - Download ERAs/EOBs, and mark claims and claim procedures as 'Received'.</summary>
		[Description("Download ERAs and Auto Receive")]
		DownloadAndReceive
	}





}









