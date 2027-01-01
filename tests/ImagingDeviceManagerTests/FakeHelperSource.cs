// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ImagingDeviceManager.TwainProtocol;

namespace ImagingDeviceManager.Tests {
	///<summary>How the operator ends a session that does not end by its own count.</summary>
	internal enum FakeHelperEnd {
		///<summary>Done, or closing the window: every image taken is delivered (XFERREADY), or CLOSEDSREQ when there is none.</summary>
		Done,
		///<summary>The sensor or its software fails: CLOSEDSREQ with EndCode as the end reason, or XFERREADY if images were taken (DAT_STATUS
		///then returns TWCC_SUCCESS: an end reason follows only a CLOSEDSREQ, section 8).</summary>
		Fail,
		///<summary>Nobody ends it: the helper runs until the application disables or closes the source.</summary>
		Never,
	}

	///<summary>The [Capture] Mode installation setting of twain-contract 1.1 section 3.</summary>
	internal enum FakeHelperMode {
		///<summary>CAP_XFERCOUNT decides (section 5).</summary>
		Auto,
		///<summary>Every session delivers one image, whatever CAP_XFERCOUNT says.</summary>
		Single,
		///<summary>CAP_XFERCOUNT 1 behaves like -1: the operator ends the batch. The host then gets more images than it asked for.</summary>
		Multi,
	}

	///<summary>The "single-shot helper DS" profile: a simulated source that behaves as twain-contract 1.1 sections 2-11 describe the
	///sensor data source, including its section 9 limitations: ShowUI is ignored (CAP_UICONTROLLABLE FALSE), CAP_DEVICEONLINE is always
	///TRUE, a disable without safe disable loses undelivered images for the host, an image that cannot be read ends the batch
	///(FailReadAtImage), and there is one notification per enable. Each MSG_ENABLEDS starts a simulated helper (the sensor software in
	///its own window); the operator's actions are scripted (ListExposures, End, EndAfterMs, EndCode). The numbers of its custom
	///capabilities and condition codes are the published ones, used here only as data of this simulated source. Script options marked
	///"not contract behaviour" are for tests of the library, not part of the profile. With the safe-disable capability TRUE, MSG_DISABLEDS
	///follows the table of twain-contract 1.1 (main 2c96a4d) section 10.2 (Disable).
	///
	///Timed behaviour runs on the FakeTwainDsm clock and wakes the application's message loop with a timer, so the default times
	///are scaled down from the contract's (15 s becomes ForcedEndMs) to keep tests fast.</summary>
	internal sealed class FakeHelperSource {
		#region Numbers from the published contract (data)
		public const ushort CapSafeDisable=0x8002;
		public const ushort CapRedeliver=0x8003;
		public const ushort CapNoActivate=0x8004;
		public const ushort CodeNoCalibration=0x8001;
		public const ushort CodeNoSensor=0x8002;
		public const ushort CodeDeviceNotAccepted=0x8003;
		public const ushort CodeSessionTimeout=0x8004;
		public const ushort CodeSoftwareFailed=0x8005;
		public const ushort CodeDisableImagesPending=0x8006;
		public const ushort CodeDisableClosing=0x8007;
		public const ushort CodeNothingToRedeliver=0x8008;
		///<summary>Reserved in the contract (section 10.1) for continuous mode; implemented here only with SupportsContinuous.</summary>
		public const ushort CapContinuous=0x8001;
		#endregion Numbers from the published contract (data)

		#region Standard capability numbers not used by the library
		public const ushort CapIndicators=0x100b;
		public const ushort CapDeviceOnline=0x100f;
		public const ushort CapEnableDsUiOnly=0x1014;
		public const ushort IcapBitOrder=0x111c;
		public const ushort IcapPlanarChunky=0x1120;
		public const ushort IcapSupportedSizes=0x1122;
		public const ushort IcapBitDepth=0x112b;
		public const ushort IcapUndefinedImageSize=0x112d;
		public const ushort IcapExtImageInfo=0x112f;
		public const ushort IcapSupportedExtImageInfo=0x115e;
		public const ushort TweiDocumentNumber=0x123a;
		public const ushort TweiPageNumber=0x123b;
		public const ushort TweiCamera=0x123c;
		public const ushort TweiFrameNumber=0x123d;
		public const ushort TweiFrame=0x123e;
		public const ushort TweiPixelFlavor=0x123f;
		public const ushort TweiTwainDirectMetadata=0x124b;
		public const ushort TwunPixels=5;
		public const ushort MsgEnableDsUiOnly=0x0503;
		public const int Dpi=1270;
		#endregion Standard capability numbers not used by the library

		#region Script and installation settings
		public string ProductName="Fake Helper Sensor";
		public FakeHelperMode Mode=FakeHelperMode.Auto;
		///<summary>False: the build of contract 1.0, where every custom capability returns TWCC_CAPUNSUPPORTED.</summary>
		public bool SupportsSafeDisable=true;
		///<summary>False: DAT_STATUSUTF8 returns TWCC_BADPROTOCOL, as in contract 1.0 or under a DSM that does not pass it through.</summary>
		public bool SupportsStatusUtf8=true;
		///<summary>The images the operator takes in each session, right after the enable.</summary>
		public List<FakePage> ListExposures=new List<FakePage>();
		public FakeHelperEnd End=FakeHelperEnd.Done;
		///<summary>Milliseconds after the enable at which the session ends, by its own count or by End.</summary>
		public int EndAfterMs;
		///<summary>With End=Fail: the end reason (section 11.1) DAT_STATUS returns after MSG_CLOSEDSREQ.</summary>
		public ushort EndCode=CodeSoftwareFailed;
		///<summary>With safe disable: how long the helper takes to exit after a refused disable asked it to close (finishing an exposure
		///being read out takes at most 10 s in the contract).</summary>
		public int CloseDelayMs=30;
		///<summary>The helper does not exit when asked; the source ends it at ForcedEndMs. Until then every safe disable is refused with
		///CodeDisableClosing (twain-contract 1.1 (main 2c96a4d) section 10.2).</summary>
		public bool IgnoresCloseRequest;
		///<summary>With safe disable: a helper still running this long after the close request is ended, and the images it saved are
		///still offered (15 s in the contract).</summary>
		public int ForcedEndMs=400;
		///<summary>Without safe disable: how long MSG_DISABLEDS blocks while the running helper closes (up to 15 s in the contract).</summary>
		public int BlockingCloseMs;
		///<summary>MSG_ENABLEDS fails with TWCC_OPERATIONERROR (the helper could not be started) and the source stays in state 4.</summary>
		public bool EnableFails;
		///<summary>Sections 5 and 9: the n-th image of a session (n of 2 or more) cannot be read. MSG_ENDXFER after image n-1 returns 0, as at
		///the end of the batch, the source goes to state 5, and image n and the later ones are not delivered: they count as kept for
		///redelivery (section 10.3). 0: every image can be read.</summary>
		public int FailReadAtImage;
		///<summary>Runs inside each MSG_ENABLEDS, after the session started and before the source wakes the host.</summary>
		public Action ActionOnEnable;
		///<summary>Not contract behaviour: runs at the start of every DAT_IMAGENATIVEXFER and DAT_IMAGEMEMXFER call (states 6 and 7).</summary>
		public Action ActionOnTransfer;
		///<summary>Not contract behaviour: after the first refused disable, one MSG_XFERREADY arrives while nothing is offered (pending
		///count 0), before the real notification. Checks that the host ignores a repeated XFERREADY with nothing pending.</summary>
		public bool SpuriousXferReadyAfterRefusal;
		///<summary>Not contract behaviour (the contract leaves TW_STATUS.Data at 0): the Data that DAT_STATUS returns with an end reason, so
		///that a test can check that DAT_STATUSUTF8 gets that whole TW_STATUS back.</summary>
		public ushort EndStatusData;
		///<summary>Not contract behaviour: MSG_SET on CAP_XFERCOUNT fails with TWCC_BADVALUE, so the count stays -1 and the operator ends
		///each session, as with a source that cannot do single acquisitions.</summary>
		public bool RefusesXferCount;
		///<summary>False: the build of contract 1.0, where ICAP_BITDEPTH has 8 only (MSG_GET lists 8, MSG_SET 16 fails with TWCC_BADVALUE).
		///True (contract 1.1 section 6.2): MSG_GET lists 8 and 16, and 16 is accepted only after ICAP_XFERMECH = TWSX_MEMORY.</summary>
		public bool Supports16Bit=true;
		///<summary>Not contract behaviour (1.1 lists 8 and 16): the depths ICAP_BITDEPTH MSG_GET lists, for example 8|14 or 8|12|14|16, each
		///above 8 accepted only after ICAP_XFERMECH = TWSX_MEMORY. Null: 8 and 16 with Supports16Bit, else 8.</summary>
		public List<int> ListBitDepths;
		///<summary>Not contract behaviour: MSG_SET ICAP_BITDEPTH of these depths fails with TWCC_BADVALUE although MSG_GET lists them.</summary>
		public HashSet<int> HashSetRefusedBitDepths=new HashSet<int>();
		///<summary>Not contract behaviour: DAT_IMAGEINFO of an image delivered at ICAP_BITDEPTH 14 (its Original16, whose samples are then 14-bit
		///values): BitsPerSample, 14 by default, and BitsPerPixel, 16 by default (right-justified in 16-bit containers); 14 makes packed samples,
		///which a host cannot read as 16-bit containers.</summary>
		public int BitsPerSampleAt14=14;
		public int BitsPerPixelAt14=16;
		///<summary>Not contract behaviour (1.1 sends uncompressed samples, section 6.2): DAT_IMAGEINFO Compression of an image delivered at more
		///than 8 bits (its Original16). TWCP_NONE by default.</summary>
		public ushort CompressionAbove8Bits=Tw.TWCP_NONE;
		///<summary>The source's TW_IDENTITY Version (MajorNum, MinorNum, Info) as the DSM reports it.</summary>
		public ushort VersionMajor=1;
		public ushort VersionMinor=1;
		public string VersionInfo="1.1.0 fake";
		///<summary>False: the build of contract 1.0, with no extended image info: ICAP_EXTIMAGEINFO and ICAP_SUPPORTEDEXTIMAGEINFO return
		///TWCC_CAPUNSUPPORTED and DAT_EXTIMAGEINFO TWCC_BADPROTOCOL. True: section 6.3.</summary>
		public bool SupportsExtImageInfo=true;
		///<summary>Not contract behaviour (1.1 lists it): False leaves TWEI_TWAINDIRECTMETADATA out of ICAP_SUPPORTEDEXTIMAGEINFO, as a TWAIN
		///2.1 to 2.3 source would; DAT_EXTIMAGEINFO still answers it.</summary>
		public bool ListsTwainDirectMetadata=true;
		///<summary>The build of contract 1.0: MSG_SET on a fixed capability succeeds with any value and changes nothing (section 12).</summary>
		public bool FixedCapsAcceptAnyValue;
		///<summary>Not contract 1.1 behaviour (CAP_DEVICEONLINE is always TRUE there, section 9; a presence check is planned, 11.3): the value
		///CAP_DEVICEONLINE reports.</summary>
		public bool DeviceOnline=true;
		///<summary>Not contract behaviour (rows are unpadded there, section 6.1): extra bytes at the end of every memory transfer row, filled with
		///0xEE so that a host that ignores BytesPerRow gets wrong pixels.</summary>
		public int MemoryRowPadding;
		///<summary>Not contract behaviour: the most rows one strip of a memory transfer holds. 0: as many as fit.</summary>
		public int MemoryRowsPerStrip;
		///<summary>Not contract behaviour (whole rows there): memory transfer strips are tiles this many columns wide, with XOffset.</summary>
		public int MemoryColumnsPerStrip;
		///<summary>Not contract 1.1 behaviour: the planned continuous mode of section 11.3 under CapContinuous. The sensor stays armed; each
		///exposure of ListExposures arrives ContinuousIntervalMs after the previous one with its own MSG_XFERREADY, MSG_ENDXFER returns 0 after
		///each image, and the source stays enabled until MSG_DISABLEDS (or End).</summary>
		public bool SupportsContinuous;
		///<summary>twain-contract 1.3 section 10.6: CAP_DEVICEEVENT can be set (a TW_ARRAY of TWTY_UINT16), and each enable then reports, before
		///anything else, the codes of ListDeviceEventsOnEnable that were selected (MSG_DEVICEEVENT, read with DAT_DEVICEEVENT). False: a 1.2
		///source, which answers TWCC_CAPUNSUPPORTED.</summary>
		public bool SupportsDeviceEvents;
		///<summary>twain-contract 1.4 "host settings": CapSettings takes a TW_ONEVALUE of TWTY_STR1024 (Section.Key=value;...) in state 4 and
		///MSG_GET answers SettingsInEffect. SettingsRefused: MSG_SET fails with TWCC_BADVALUE. False: a 1.3 source (TWCC_CAPUNSUPPORTED).</summary>
		public bool SupportsSettings;
		public bool SettingsRefused;
		public const ushort CapSettings=0x8005;
		///<summary>What the host last set (null: never).</summary>
		public string HostSettings;
		public int CountSettingsSet;
		public string SettingsInEffect="Sensor.XRayMa=2@host;Capture.Hd=0@default";
		///<summary>twain-contract 1.4 settings description: CapSettingsSchema answers MSG_GET with a TW_ARRAY of TWTY_STR1024 chunks of this
		///text (1025 bytes each). Null: a 1.3 source (TWCC_CAPUNSUPPORTED).</summary>
		public string SettingsSchemaJson;
		public const ushort CapSettingsSchema=0x8006;
		///<summary>IMG-CAPLABEL: what CAP_SUPPORTEDCAPS MSG_GET lists (a TW_ARRAY of TWTY_UINT16). Null: the source does not answer it.</summary>
		public List<ushort> ListSupportedCaps;
		///<summary>IMG-CAPLABEL: MSG_GETLABEL and MSG_GETHELP answers by capability, as UTF-8 bytes (Encoding.UTF8.GetBytes for text); a capability
		///missing here answers TWCC_BADPROTOCOL, as a TWAIN 1 source does.</summary>
		public Dictionary<ushort,byte[]> DictLabels=new Dictionary<ushort,byte[]>();
		public Dictionary<ushort,byte[]> DictHelps=new Dictionary<ushort,byte[]>();
		///<summary>The item type of those answers: a TWTY_STR type (inline) or TWTY_HANDLE (a handle to the bytes).</summary>
		public ushort LabelItemType=Tw.TWTY_STR255;
		///<summary>The container type of those answers (TWON_ONEVALUE as TWAIN says).</summary>
		public ushort LabelConType=Tw.TWON_ONEVALUE;
		public List<uint> ListDeviceEventsOnEnable=new List<uint>();
		///<summary>The codes the host selected with CAP_DEVICEEVENT, in its order.</summary>
		public List<ushort> ListDeviceEventsSelected=new List<ushort>();
		private readonly Queue<uint> _queueDeviceEvents=new Queue<uint>();
		private uint _deviceEventCurrent;
		public int ContinuousIntervalMs=20;
		///<summary>Not contract behaviour: in continuous mode, after each MSG_ENDXFER that returns 0, one MSG_XFERREADY arrives with nothing
		///pending.</summary>
		public bool SpuriousXferReadyAfterEachImage;
		///<summary>The redelivery capability as W15 first planned it: it stays TRUE until MSG_CLOSEDS, so every enable after it is a
		///redelivery. Contract 1.1 clears it with the enable that uses it (section 10.3).</summary>
		public bool RedeliverKeptUntilClose;
		///<summary>Not contract behaviour: a successful MSG_ENABLEDS returns TWRC_CHECKSTATUS (TWAIN: the source shows its UI although asked
		///not to).</summary>
		public bool EnableReturnsCheckStatus;
		///<summary>Not contract behaviour: MSG_SET ICAP_XFERMECH TWSX_MEMORY fails with TWCC_BADVALUE, as for a source with native transfers only.</summary>
		public bool RefusesMemoryTransfer;
		///<summary>Not contract behaviour: MSG_SET ICAP_BITDEPTH 8 fails with TWCC_BADVALUE.</summary>
		public bool RefusesBitDepth8;
		///<summary>Not contract behaviour (section 4 resets the depth to 8 and returns TWRC_CHECKSTATUS): MSG_SET ICAP_XFERMECH TWSX_NATIVE while
		///ICAP_BITDEPTH is 16 (or another depth above 8) returns TWRC_SUCCESS and leaves the depth as it is.</summary>
		public bool NativeKeepsBitDepth16;
		///<summary>Not contract behaviour: the TW_INFO.ReturnCode DAT_EXTIMAGEINFO gives TWEI_TWAINDIRECTMETADATA (TWRC_INFONOTSUPPORTED or
		///TWRC_DATANOTAVAILABLE for a source without it for this image). TWRC_SUCCESS: the metadata.</summary>
		public ushort MetadataReturnCode=Tw.TWRC_SUCCESS;
		///<summary>Not contract behaviour (each enable delivers its images with one notification): an exposure the helper is still reading out
		///when MSG_ENDXFER reports none left. The helper keeps running, so a safe disable is then refused with CodeDisableClosing, and the image
		///is offered with MSG_XFERREADY when the helper ends. Used once.</summary>
		public FakePage LateExposure;
		///<summary>IMG-DISP (docs/specs/xray-display-rendering.md 3, 6.1): the custom extended image information item that carries the source's
		///8-bit display image of a 16-bit image (the example contract's number is 0x8001), or null: the build has none. Listed in
		///ICAP_SUPPORTEDEXTIMAGEINFO when ListsDisplayItem; the metadata then always has display (an object at 16 bits, null at 8 bits).</summary>
		public ushort? DisplayItem;
		public bool ListsDisplayItem=true;
		///<summary>Not contract behaviour, for refusal tests: the item's ReturnCode (TWRC_SUCCESS: the display image at 16 bits, and
		///TWRC_DATANOTAVAILABLE at 8 bits as the contract says).</summary>
		public ushort DisplayReturnCode=Tw.TWRC_SUCCESS;
		public ushort DisplayItemType=Tw.TWTY_HANDLE;
		public ushort DisplayNumItems=1;
		///<summary>Not contract behaviour: a non-success item that still carries a handle in Item (the host must never read or free it). The
		///handle is kept in ListDisplayHandlesNotHandedOver; the test frees it.</summary>
		public bool DisplayHandleInNonSuccessItem;
		///<summary>Non-zero: a DAT_EXTIMAGEINFO call that asks for the display item fails as a whole with this condition code (TWCC_SEQERROR,
		///TWCC_BADVALUE).</summary>
		public ushort DisplayFailCondition;
		///<summary>Not contract behaviour: the handle's block is this many bytes shorter than the DIB it holds.</summary>
		public int DisplayBlockShortBy;
		///<summary>The source's adjust settings (section 3, neutral by default): the display image is rotated clockwise by this many degrees and then
		///mirrored ("none", "h", "v", "both"), and the metadata's display.adjustments says so.</summary>
		public int DisplayRotate;
		public string DisplayFlip="none";
		///<summary>display.rendering in the metadata.</summary>
		public string DisplayRendering="vendor8-hd";
		///<summary>Not contract behaviour: the display image to hand over instead of the one made from the page (a crafted DIB), or null.</summary>
		public Func<FakePage,byte[]> FuncDisplayDib;
		///<summary>Not contract behaviour: the metadata's display member as JSON text instead of the one made (for example "null" or "7"), or null.</summary>
		public string DisplayMemberJson;
		///<summary>DAT_EXTIMAGEINFO calls that asked for the display item, and the handles the source handed over with it.</summary>
		public int CountDisplayCalls;
		public readonly List<IntPtr> ListDisplayHandles=new List<IntPtr>();
		public readonly List<IntPtr> ListDisplayHandlesNotHandedOver=new List<IntPtr>();
		#endregion Script and installation settings

		#region Observations
		///<summary>TWAIN state as the source sees it: 3 closed, 4 open, 5 enabled, 6 an image ready, 7 transferring.</summary>
		public int State=3;
		public int CountEnable;
		public ushort LastShowUI;
		///<summary>Images delivered: a transfer that returned TWRC_XFERDONE followed by MSG_ENDXFER (section 10.3).</summary>
		public int CountDelivered;
		///<summary>Undelivered images dropped for the host by a disable or close without safe disable (section 7).</summary>
		public int CountLostForHost;
		///<summary>Undelivered images left with the source by a reset, a failed transfer or the host's way-out disable; a redelivery
		///could still offer them (sections 5, 10.2, 10.3).</summary>
		public int CountKeptForRedelivery;
		public int CountStatusText;
		///<summary>MSG_SET calls on fixed capabilities (section 4), whatever their result. The capture session never sends one.</summary>
		public int CountFixedCapSet;
		///<summary>DAT_EXTIMAGEINFO calls the source answered.</summary>
		public int CountExtImageInfo;
		///<summary>Enables that were redeliveries (section 10.3).</summary>
		public int CountRedeliveryEnables;
		///<summary>The captureId of every delivered image, in order.</summary>
		public readonly List<string> ListDeliveredCaptureIds=new List<string>();
		///<summary>Undelivered images of the most recent session that a redelivery would offer (section 10.3).</summary>
		public int CountRedeliverable => _listRedeliverable.Count;
		///<summary>The TW_STATUS the last DAT_STATUSUTF8 was asked to translate.</summary>
		public TW_STATUS LastStatusTranslated;
		public bool IsHelperRunning => _isRunning;
		///<summary>The condition code of the most recent failed call, until DAT_STATUS reads it.</summary>
		public ushort LastFailureCode => _lastFailureCode;
		public readonly Dictionary<ushort,int> DictCaps=new Dictionary<ushort,int>();
		#endregion Observations

		private FakeTwainDsm _dsm;
		private bool _isRunning;
		///<summary>Images the helper saved that are not delivered yet. The first is the one offered or in transfer in states 6-7.</summary>
		private readonly List<FakePage> _listUndelivered=new List<FakePage>();
		private bool _isCurrentTransferred;
		///<summary>Images of the session ended with MSG_ENDXFER so far.</summary>
		private int _countEnded;
		private int _rowCursor;
		private ushort _notificationPending;
		///<summary>The helper has ended (or a redelivery started) and its one notification (section 5) is not delivered yet. _notificationPending
		///also carries the MSG_XFERREADY sent again after an images-pending refusal, which is not that notification.</summary>
		private bool _isEndNotificationPending;
		private bool _isSpuriousPending;
		private bool _hasRefusedOnce;
		private bool _isLastDisableRefused;
		private ushort _endReason;
		private ushort _endReasonScheduled;
		private ushort _lastFailureCode;
		private long _endDueMs=-1;
		private long _closeDueMs=-1;
		private long _forcedEndDueMs=-1;
		private int _colCursor;
		private int _bandRows;
		private bool _isContinuous;
		private bool _isRedeliverySession;
		private long _exposureDueMs=-1;
		private readonly List<FakePage> _listContinuousQueue=new List<FakePage>();
		///<summary>Undelivered images of the most recent capture session (section 10.3).</summary>
		private readonly List<FakePage> _listRedeliverable=new List<FakePage>();
		private readonly Dictionary<FakePage,string> _dictCaptureIds=new Dictionary<FakePage,string>();
		private readonly Dictionary<FakePage,int> _dictSequences=new Dictionary<FakePage,int>();
		///<summary>LateExposure while the helper reads it out; offered when the helper ends.</summary>
		private FakePage _pageLate;

		public FakeHelperSource() {
		}

		public FakeHelperSource(string productName) {
			ProductName=productName;
		}

		///<summary>Undelivered images the source holds right now.</summary>
		public int CountUndelivered => _listUndelivered.Count;

		#region Open and close
		///<summary>MSG_OPENDS: state 4, every capability back to its default (section 4).</summary>
		public void OnOpen(FakeTwainDsm dsm) {
			_dsm=dsm;
			State=4;
			DictCaps.Clear();
			DictCaps[Tw.CAP_XFERCOUNT]=-1;
			DictCaps[Tw.ICAP_XFERMECH]=Tw.TWSX_NATIVE;
			DictCaps[IcapBitDepth]=8;
			DictCaps[Tw.ICAP_UNITS]=Tw.TWUN_INCHES;
			DictCaps[IcapExtImageInfo]=0;
			DictCaps[CapSafeDisable]=0;
			DictCaps[CapRedeliver]=0;
			DictCaps[CapNoActivate]=0;
			if(SupportsContinuous) {
				DictCaps[CapContinuous]=0;
			}
			_lastFailureCode=0;
		}

		///<summary>MSG_CLOSEDS: ends a running session as a disable without safe disable does, then closes (section 7).</summary>
		public void OnClose() {
			if(State>=5) {
				EndWithoutSafeDisable();
			}
			State=3;
		}
		#endregion Open and close

		public ushort Entry(uint dg,ushort dat,ushort msg,IntPtr data) {
			Advance();
			if(dg==Tw.DG_CONTROL) {
				switch(dat) {
					case Tw.DAT_STATUS: return Status(data);
					case Tw.DAT_STATUSUTF8: return StatusUtf8(data);
					case Tw.DAT_CAPABILITY: return Capability(msg,data);
					case Tw.DAT_USERINTERFACE: return UserInterface(msg,data);
					case Tw.DAT_EVENT: return ProcessEvent(data);
					case Tw.DAT_PENDINGXFERS: return PendingXfers(msg,data);
					case Tw.DAT_SETUPMEMXFER: return SetupMemXfer(data);
					case Tw.DAT_DEVICEEVENT: return DeviceEvent(msg,data);
				}
			}
			if(dg==Tw.DG_IMAGE) {
				switch(dat) {
					case Tw.DAT_IMAGEINFO: return ImageInfo(data);
					case Tw.DAT_IMAGENATIVEXFER: return NativeXfer(data);
					case Tw.DAT_IMAGEMEMXFER: return MemXfer(data);
					case Tw.DAT_EXTIMAGEINFO: return ExtImageInfo(data);
				}
			}
			return Fail(Tw.TWCC_BADPROTOCOL);
		}

		private ushort Fail(ushort conditionCode) {
			_lastFailureCode=conditionCode;
			return Tw.TWRC_FAILURE;
		}

		#region Session timing
		///<summary>Applies whatever became due since the last call: the session ending by its count or by the operator, the helper
		///exiting after a close request, or being ended at ForcedEndMs. Then sets the wake timer for the next due time.</summary>
		private void Advance() {
			long now=_dsm==null ? 0 : _dsm.NowMs;
			if(_isRunning && _endDueMs>=0 && now>=_endDueMs) {
				EndSession(_endReasonScheduled);
			}
			if(_isRunning && _closeDueMs>=0 && now>=_closeDueMs) {
				EndSession(0);
			}
			if(_isRunning && _forcedEndDueMs>=0 && now>=_forcedEndDueMs) {
				EndSession(0);
			}
			if(_isRunning && _isContinuous && _exposureDueMs>=0 && now>=_exposureDueMs && _listContinuousQueue.Count>0) {
				//The next exposure of continuous mode: offered with its own MSG_XFERREADY when the source waits in state 5.
				_listUndelivered.Add(_listContinuousQueue[0]);
				_listContinuousQueue.RemoveAt(0);
				_exposureDueMs=_listContinuousQueue.Count>0 ? now+ContinuousIntervalMs : -1;
				if(State==5) {
					_notificationPending=Tw.MSG_XFERREADY;
					_dsm?.WakeHostNow();
				}
			}
			Reschedule();
		}

		private void Reschedule() {
			if(_dsm==null) {
				return;
			}
			long due=-1;
			if(_isRunning) {
				foreach(long dueMs in new[] { _endDueMs,_closeDueMs,_forcedEndDueMs,_isContinuous ? _exposureDueMs : -1 }) {
					if(dueMs>=0 && (due<0 || dueMs<due)) {
						due=dueMs;
					}
				}
			}
			if(due<0) {
				_dsm.StopWakeTimer();
				return;
			}
			_dsm.WakeHostAfter(Math.Max(1,due-_dsm.NowMs));
		}

		///<summary>The helper has ended: the source sends exactly one notification (section 5): MSG_XFERREADY if it has images to offer,
		///otherwise MSG_CLOSEDSREQ, which alone carries endReason (section 8: a custom code after a MSG_CLOSEDSREQ that had a reason,
		///otherwise TWCC_SUCCESS).</summary>
		private void EndSession(ushort endReason) {
			if(_pageLate!=null) {
				_listUndelivered.Add(_pageLate);
				_pageLate=null;
			}
			_isRunning=false;
			_exposureDueMs=-1;
			_endDueMs=-1;
			_closeDueMs=-1;
			_forcedEndDueMs=-1;
			_notificationPending=_listUndelivered.Count>0 ? Tw.MSG_XFERREADY : Tw.MSG_CLOSEDSREQ;
			_isEndNotificationPending=true;
			_endReason=_notificationPending==Tw.MSG_CLOSEDSREQ ? endReason : (ushort)0;
			_dsm?.WakeHostNow();
		}

		///<summary>A disable or close without safe disable: the running helper is closed, and images not transferred are not delivered
		///to the host (section 7).</summary>
		private void EndWithoutSafeDisable() {
			if(_isRunning && BlockingCloseMs>0) {
				Thread.Sleep(BlockingCloseMs);
			}
			CountLostForHost+=_listUndelivered.Count;
			AddRedeliverable(_listUndelivered);
			_listUndelivered.Clear();
			FinishDisable();
		}

		///<summary>Images that stay undelivered: a redelivery of this, the most recent session, can still offer them (sections 7, 10.3).</summary>
		private void AddRedeliverable(IEnumerable<FakePage> listPages) {
			foreach(FakePage page in listPages) {
				if(!_listRedeliverable.Contains(page)) {
					_listRedeliverable.Add(page);
				}
			}
		}

		private void FinishDisable() {
			_pageLate=null;
			_isRunning=false;
			_isContinuous=false;
			_isRedeliverySession=false;
			_exposureDueMs=-1;
			_listContinuousQueue.Clear();
			_endDueMs=-1;
			_closeDueMs=-1;
			_forcedEndDueMs=-1;
			_notificationPending=Tw.MSG_NULL;
			_isEndNotificationPending=false;
			_isSpuriousPending=false;
			_isLastDisableRefused=false;
			_endReason=0;
			State=4;
			_dsm?.StopWakeTimer();
		}
		#endregion Session timing

		#region Status
		///<summary>Section 8: the code of the most recent failed call, cleared by the read; when there is none, the end reason of the
		///session, kept until a disable succeeds; otherwise TWCC_SUCCESS.</summary>
		private ushort Status(IntPtr data) {
			ushort code;
			ushort dataStatus=0;
			if(_lastFailureCode!=0) {
				code=_lastFailureCode;
				_lastFailureCode=0;
			}
			else {
				code=_endReason;
				dataStatus=_endReason==0 ? (ushort)0 : EndStatusData;
			}
			Marshal.StructureToPtr(new TW_STATUS { ConditionCode=code,Data=dataStatus },data,false);
			return Tw.TWRC_SUCCESS;
		}

		public static string GetText(ushort conditionCode) {
			switch(conditionCode) {
				case Tw.TWCC_SUCCESS: return "No error.";
				case CodeNoCalibration: return "The connected sensor has no calibration on this computer.";
				case CodeNoSensor: return "No sensor is connected \u2014 check the cable.";
				case CodeDeviceNotAccepted: return "The connected sensor is not accepted.";
				case CodeSessionTimeout: return "The session timed out without an image.";
				case CodeSoftwareFailed: return "The sensor software failed.";
				case CodeDisableImagesPending: return "Disable refused: images are not transferred yet.";
				case CodeDisableClosing: return "Disable refused: the sensor software is closing.";
				default: return "Condition code "+conditionCode+".";
			}
		}

		///<summary>Section 8: English text for Status.ConditionCode, UTF-8 and NUL-terminated, Size including the NUL, in a handle the
		///host frees (section 6.4).</summary>
		private ushort StatusUtf8(IntPtr data) {
			if(!SupportsStatusUtf8) {
				return Fail(Tw.TWCC_BADPROTOCOL);
			}
			TW_STATUSUTF8 statusUtf8=(TW_STATUSUTF8)Marshal.PtrToStructure(data,typeof(TW_STATUSUTF8));
			LastStatusTranslated=statusUtf8.Status;
			byte[] text=Encoding.UTF8.GetBytes(GetText(statusUtf8.Status.ConditionCode)+"\0");
			IntPtr handle=_dsm.SourceAllocate(text.Length);
			IntPtr p=NativeMethods.GlobalLock(handle);
			Marshal.Copy(text,0,p,text.Length);
			NativeMethods.GlobalUnlock(handle);
			statusUtf8.Size=(uint)text.Length;
			statusUtf8.UTF8string=handle;
			Marshal.StructureToPtr(statusUtf8,data,false);
			CountStatusText++;
			return Tw.TWRC_SUCCESS;
		}
		#endregion Status

		#region Capabilities
		private bool IsCustomCap(ushort cap) {
			return cap==CapSafeDisable || cap==CapRedeliver || cap==CapNoActivate || cap==CapContinuous;
		}

		private bool IsSettable(ushort cap) {
			if(cap==IcapExtImageInfo && !SupportsExtImageInfo) {
				return false;
			}
			return DictCaps.ContainsKey(cap) && (!IsCustomCap(cap) || SupportsSafeDisable);
		}

		///<summary>The 7 items of section 6.3, as ICAP_SUPPORTEDEXTIMAGEINFO lists them.</summary>
		public List<int> GetSupportedExtImageInfo() {
			List<int> listItems=new List<int> { TweiDocumentNumber,TweiPageNumber,TweiCamera,TweiFrameNumber,TweiFrame,TweiPixelFlavor };
			if(ListsTwainDirectMetadata) {
				listItems.Add(TweiTwainDirectMetadata);
			}
			if(DisplayItem!=null && ListsDisplayItem) {
				listItems.Add(DisplayItem.Value);
			}
			return listItems;
		}

		///<summary>Item type and value of a fixed capability (section 4), or false when the capability is not one.</summary>
		private bool TryGetFixed(ushort cap,out ushort itemType,out int value) {
			itemType=Tw.TWTY_UINT16;
			value=0;
			switch(cap) {
				case Tw.ICAP_PIXELTYPE: value=Tw.TWPT_GRAY; return true;
				case Tw.ICAP_COMPRESSION: value=Tw.TWCP_NONE; return true;
				case Tw.ICAP_PIXELFLAVOR: value=Tw.TWPF_CHOCOLATE; return true;
				case IcapBitOrder: value=0; return true;//TWBO_LSBFIRST
				case IcapPlanarChunky: value=0; return true;//TWPC_CHUNKY
				case IcapSupportedSizes: value=0; return true;//TWSS_NONE
				case Tw.ICAP_XRESOLUTION:
				case Tw.ICAP_YRESOLUTION:
					itemType=Tw.TWTY_FIX32;
					value=(int)TW_FIX32.FromDouble(Dpi).ToUInt32();
					return true;
				case Tw.CAP_UICONTROLLABLE: itemType=Tw.TWTY_BOOL; value=0; return true;
				case CapIndicators: itemType=Tw.TWTY_BOOL; value=1; return true;
				case CapDeviceOnline: itemType=Tw.TWTY_BOOL; value=DeviceOnline ? 1 : 0; return true;
				case CapEnableDsUiOnly: itemType=Tw.TWTY_BOOL; value=0; return true;
				case IcapUndefinedImageSize: itemType=Tw.TWTY_BOOL; value=1; return true;
			}
			return false;
		}

		private static ushort GetSettableItemType(ushort cap) {
			if(cap==Tw.CAP_XFERCOUNT) {
				return Tw.TWTY_INT16;
			}
			if(cap==Tw.ICAP_XFERMECH || cap==IcapBitDepth || cap==Tw.ICAP_UNITS) {
				return Tw.TWTY_UINT16;
			}
			return Tw.TWTY_BOOL;
		}

		///<summary>IMG-CAPLABEL: a label or help answer from dict, in LabelConType and LabelItemType: inline for a TWTY_STR type (the bytes cut to
		///the type's size less its NUL), or a TWTY_HANDLE to the bytes and a NUL.</summary>
		private ushort CapabilityText(ushort cap,Dictionary<ushort,byte[]> dict,IntPtr data,TW_CAPABILITY capability) {
			byte[] arrayText;
			if(!dict.TryGetValue(cap,out arrayText)) {
				return Fail(Tw.TWCC_BADPROTOCOL);
			}
			IntPtr hContainer;
			if(LabelItemType==Tw.TWTY_HANDLE) {
				IntPtr hText=_dsm.SourceAllocate(arrayText.Length+1);
				IntPtr pText=NativeMethods.GlobalLock(hText);
				Marshal.Copy(arrayText,0,pText,arrayText.Length);
				Marshal.WriteByte(pText,arrayText.Length,0);
				NativeMethods.GlobalUnlock(hText);
				hContainer=_dsm.SourceAllocate(TwContainer.OneValueItemOffset+IntPtr.Size);
				IntPtr pContainer=NativeMethods.GlobalLock(hContainer);
				Marshal.WriteInt16(pContainer,0,(short)Tw.TWTY_HANDLE);
				Marshal.WriteIntPtr(pContainer,TwContainer.OneValueItemOffset,hText);
				NativeMethods.GlobalUnlock(hContainer);
			}
			else {
				int sizeType=TwainSession.GetStringTypeSize(LabelItemType);
				if(sizeType==0) {
					sizeType=4;//a wrong type on purpose: the host must refuse it
				}
				byte[] arrayItem=new byte[sizeType];
				Array.Copy(arrayText,arrayItem,Math.Min(arrayText.Length,sizeType-1));
				hContainer=_dsm.SourceAllocate(TwContainer.OneValueItemOffset+sizeType);
				IntPtr pContainer=NativeMethods.GlobalLock(hContainer);
				Marshal.WriteInt16(pContainer,0,(short)LabelItemType);
				Marshal.Copy(arrayItem,0,pContainer+TwContainer.OneValueItemOffset,arrayItem.Length);
				NativeMethods.GlobalUnlock(hContainer);
			}
			capability.ConType=LabelConType;
			capability.hContainer=hContainer;
			Marshal.StructureToPtr(capability,data,false);
			return Tw.TWRC_SUCCESS;
		}

		private ushort Capability(ushort msg,IntPtr data) {
			if(State<4) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			TW_CAPABILITY capability=(TW_CAPABILITY)Marshal.PtrToStructure(data,typeof(TW_CAPABILITY));
			ushort cap=capability.Cap;
			if(msg==Tw.MSG_GETLABEL || msg==Tw.MSG_GETHELP) {
				return CapabilityText(cap,msg==Tw.MSG_GETLABEL ? DictLabels : DictHelps,data,capability);
			}
			if(cap==Tw.CAP_SUPPORTEDCAPS && ListSupportedCaps!=null) {
				if(msg!=Tw.MSG_GET && msg!=Tw.MSG_GETCURRENT) {
					return Fail(Tw.TWCC_CAPBADOPERATION);
				}
				IntPtr hArray=_dsm.SourceAllocate(6+2*ListSupportedCaps.Count);
				IntPtr pArray=NativeMethods.GlobalLock(hArray);
				Marshal.WriteInt16(pArray,0,(short)Tw.TWTY_UINT16);
				Marshal.WriteInt32(pArray,2,ListSupportedCaps.Count);
				for(int i=0;i<ListSupportedCaps.Count;i++) {
					Marshal.WriteInt16(pArray,6+2*i,unchecked((short)ListSupportedCaps[i]));
				}
				NativeMethods.GlobalUnlock(hArray);
				capability.ConType=Tw.TWON_ARRAY;
				capability.hContainer=hArray;
				Marshal.StructureToPtr(capability,data,false);
				return Tw.TWRC_SUCCESS;
			}
			if(cap==CapSettingsSchema && SettingsSchemaJson!=null) {
				if(msg!=Tw.MSG_GET && msg!=Tw.MSG_GETCURRENT) {
					return Fail(Tw.TWCC_CAPBADOPERATION);
				}
				byte[] arrayJson=Encoding.UTF8.GetBytes(SettingsSchemaJson);
				int countChunks=Math.Max(1,(arrayJson.Length+1024)/1025);
				IntPtr hArray=_dsm.SourceAllocate(6+countChunks*1026);
				IntPtr pArray=NativeMethods.GlobalLock(hArray);
				Marshal.WriteInt16(pArray,0,(short)Tw.TWTY_STR1024);
				Marshal.WriteInt32(pArray,2,countChunks);
				for(int i=0;i<countChunks;i++) {
					byte[] arrayChunk=new byte[1026];
					Array.Copy(arrayJson,i*1025,arrayChunk,0,Math.Max(0,Math.Min(1025,arrayJson.Length-i*1025)));
					Marshal.Copy(arrayChunk,0,pArray+6+i*1026,arrayChunk.Length);
				}
				NativeMethods.GlobalUnlock(hArray);
				capability.ConType=Tw.TWON_ARRAY;
				capability.hContainer=hArray;
				Marshal.StructureToPtr(capability,data,false);
				return Tw.TWRC_SUCCESS;
			}
			if(cap==CapSettings && SupportsSettings) {
				if(msg==Tw.MSG_GET || msg==Tw.MSG_GETCURRENT) {
					IntPtr hContainerOut=_dsm.SourceAllocate(TwContainer.OneValueItemOffset+1026);
					IntPtr pContainerOut=NativeMethods.GlobalLock(hContainerOut);
					byte[] arrayItem=new byte[1026];
					byte[] arrayText=Encoding.UTF8.GetBytes(SettingsInEffect??"");
					Array.Copy(arrayText,arrayItem,Math.Min(arrayText.Length,1025));
					Marshal.WriteInt16(pContainerOut,0,(short)Tw.TWTY_STR1024);
					Marshal.Copy(arrayItem,0,pContainerOut+TwContainer.OneValueItemOffset,arrayItem.Length);
					NativeMethods.GlobalUnlock(hContainerOut);
					capability.ConType=Tw.TWON_ONEVALUE;
					capability.hContainer=hContainerOut;
					Marshal.StructureToPtr(capability,data,false);
					return Tw.TWRC_SUCCESS;
				}
				if(msg!=Tw.MSG_SET) {
					return Fail(Tw.TWCC_CAPBADOPERATION);
				}
				if(State!=4) {
					return Fail(Tw.TWCC_SEQERROR);
				}
				if(capability.ConType!=Tw.TWON_ONEVALUE || capability.hContainer==IntPtr.Zero) {
					return Fail(Tw.TWCC_BADVALUE);
				}
				IntPtr pContainerIn=NativeMethods.GlobalLock(capability.hContainer);
				ushort itemTypeIn=(ushort)Marshal.ReadInt16(pContainerIn,0);
				byte[] arrayIn=new byte[1026];
				Marshal.Copy(pContainerIn+TwContainer.OneValueItemOffset,arrayIn,0,arrayIn.Length);
				NativeMethods.GlobalUnlock(capability.hContainer);
				if(itemTypeIn!=Tw.TWTY_STR1024 || SettingsRefused) {
					return Fail(Tw.TWCC_BADVALUE);
				}
				int length=Array.IndexOf(arrayIn,(byte)0);
				HostSettings=Encoding.UTF8.GetString(arrayIn,0,length<0 ? arrayIn.Length : length);
				CountSettingsSet++;
				return Tw.TWRC_SUCCESS;
			}
			if(cap==Tw.CAP_DEVICEEVENT && SupportsDeviceEvents) {
				if(msg!=Tw.MSG_SET) {
					return Fail(Tw.TWCC_CAPBADOPERATION);
				}
				if(State!=4) {
					return Fail(Tw.TWCC_SEQERROR);
				}
				if(capability.ConType!=Tw.TWON_ARRAY || capability.hContainer==IntPtr.Zero) {
					return Fail(Tw.TWCC_BADVALUE);
				}
				IntPtr pContainer=NativeMethods.GlobalLock(capability.hContainer);
				ListDeviceEventsSelected.Clear();
				if(Marshal.ReadInt16(pContainer,0)==(short)Tw.TWTY_UINT16) {
					int count=Marshal.ReadInt32(pContainer,2);
					for(int i=0;i<count;i++) {
						ListDeviceEventsSelected.Add((ushort)Marshal.ReadInt16(pContainer,6+2*i));
					}
				}
				NativeMethods.GlobalUnlock(capability.hContainer);
				return Tw.TWRC_SUCCESS;
			}
			if(cap==IcapSupportedExtImageInfo) {
				return SupportedExtImageInfo(msg,data,capability);
			}
			ushort itemType;
			int valueFixed;
			bool isFixed=TryGetFixed(cap,out itemType,out valueFixed);
			bool isSettable=IsSettable(cap);
			if(!isFixed && !isSettable) {
				return Fail(Tw.TWCC_CAPUNSUPPORTED);
			}
			if(isSettable) {
				itemType=GetSettableItemType(cap);
			}
			switch(msg) {
				case Tw.MSG_QUERYSUPPORT:
					int support=isSettable ? (Tw.TWQC_GET|Tw.TWQC_SET|Tw.TWQC_GETDEFAULT|Tw.TWQC_GETCURRENT|Tw.TWQC_RESET)
						: (Tw.TWQC_GET|Tw.TWQC_GETDEFAULT|Tw.TWQC_GETCURRENT);
					WriteOneValue(data,capability,Tw.TWTY_INT32,support);
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_GET:
					if(cap==IcapBitDepth) {
						//The values the source offers (section 4), with the current one.
						List<int> listDepths=GetOfferedBitDepths();
						WriteEnumeration(data,capability,itemType,listDepths,Math.Max(0,listDepths.IndexOf(DictCaps[cap])));
						return Tw.TWRC_SUCCESS;
					}
					WriteOneValue(data,capability,itemType,isSettable ? DictCaps[cap] : valueFixed);
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_GETCURRENT:
					WriteOneValue(data,capability,itemType,isSettable ? DictCaps[cap] : valueFixed);
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_GETDEFAULT:
					WriteOneValue(data,capability,itemType,isSettable ? GetDefault(cap) : valueFixed);
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_RESET:
					if(State!=4) {
						return Fail(Tw.TWCC_SEQERROR);
					}
					if(isSettable) {
						DictCaps[cap]=GetDefault(cap);
					}
					WriteOneValue(data,capability,itemType,isSettable ? DictCaps[cap] : valueFixed);
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_SET:
					if(State!=4) {
						return Fail(Tw.TWCC_SEQERROR);
					}
					if(capability.ConType!=Tw.TWON_ONEVALUE || capability.hContainer==IntPtr.Zero) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					int value=ReadOneValue(capability.hContainer,itemType);
					return isSettable ? SetSettable(cap,value) : SetFixed(cap,value,valueFixed);
			}
			return Fail(Tw.TWCC_CAPBADOPERATION);
		}

		///<summary>What ICAP_BITDEPTH MSG_GET lists (ListBitDepths, or 8 and 16 with Supports16Bit, else 8).</summary>
		private List<int> GetOfferedBitDepths() {
			if(ListBitDepths!=null) {
				return new List<int>(ListBitDepths);
			}
			return Supports16Bit ? new List<int> { 8,16 } : new List<int> { 8 };
		}

		private static int GetDefault(ushort cap) {
			switch(cap) {
				case Tw.CAP_XFERCOUNT: return -1;
				case Tw.ICAP_XFERMECH: return Tw.TWSX_NATIVE;
				case IcapBitDepth: return 8;
				default: return 0;
			}
		}

		private ushort SetSettable(ushort cap,int value) {
			switch(cap) {
				case Tw.CAP_XFERCOUNT:
					if(value<-1 || RefusesXferCount) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					DictCaps[cap]=value==0 ? -1 : value;//Setting 0 stores -1 (section 4).
					return Tw.TWRC_SUCCESS;
				case Tw.ICAP_XFERMECH:
					if((value!=Tw.TWSX_NATIVE && value!=Tw.TWSX_MEMORY) || (value==Tw.TWSX_MEMORY && RefusesMemoryTransfer)) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					DictCaps[cap]=value;
					if(value==Tw.TWSX_NATIVE && DictCaps[IcapBitDepth]>8 && !NativeKeepsBitDepth16) {
						DictCaps[IcapBitDepth]=8;
						return Tw.TWRC_CHECKSTATUS;
					}
					return Tw.TWRC_SUCCESS;
				case IcapBitDepth:
					if(value!=8 && !(GetOfferedBitDepths().Contains(value) && DictCaps[Tw.ICAP_XFERMECH]==Tw.TWSX_MEMORY)) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					if((value==8 && RefusesBitDepth8) || HashSetRefusedBitDepths.Contains(value)) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					DictCaps[cap]=value;
					return Tw.TWRC_SUCCESS;
				case Tw.ICAP_UNITS:
					if(value!=Tw.TWUN_INCHES && value!=TwunPixels) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					DictCaps[cap]=value;
					return Tw.TWRC_SUCCESS;
				default://BOOL capabilities
					if(value!=0 && value!=1) {
						return Fail(Tw.TWCC_BADVALUE);
					}
					DictCaps[cap]=value;
					return Tw.TWRC_SUCCESS;
			}
		}

		///<summary>Section 4: a fixed capability accepts its one value and fails with TWCC_BADVALUE for any other, except that
		///CAP_INDICATORS FALSE and another resolution return TWRC_CHECKSTATUS and change nothing, and ICAP_UNDEFINEDIMAGESIZE accepts
		///TRUE and FALSE.</summary>
		private ushort SetFixed(ushort cap,int value,int valueFixed) {
			CountFixedCapSet++;
			if(value==valueFixed || FixedCapsAcceptAnyValue) {
				return Tw.TWRC_SUCCESS;
			}
			if(cap==CapIndicators && value==0) {
				return Tw.TWRC_CHECKSTATUS;
			}
			if(cap==Tw.ICAP_XRESOLUTION || cap==Tw.ICAP_YRESOLUTION) {
				return Tw.TWRC_CHECKSTATUS;
			}
			if(cap==IcapUndefinedImageSize && (value==0 || value==1)) {
				return Tw.TWRC_SUCCESS;
			}
			return Fail(Tw.TWCC_BADVALUE);
		}

		private static int ReadOneValue(IntPtr hContainer,ushort itemType) {
			IntPtr pContainer=NativeMethods.GlobalLock(hContainer);
			try {
				int raw=Marshal.ReadInt32(pContainer,TwContainer.OneValueItemOffset);
				switch(itemType) {
					case Tw.TWTY_INT16: return (short)(raw&0xffff);
					case Tw.TWTY_UINT16:
					case Tw.TWTY_BOOL: return raw&0xffff;
					default: return raw;
				}
			}
			finally {
				NativeMethods.GlobalUnlock(hContainer);
			}
		}

		///<summary>ICAP_SUPPORTEDEXTIMAGEINFO (section 4: fixed): a TW_ARRAY of the items of section 6.3.</summary>
		private ushort SupportedExtImageInfo(ushort msg,IntPtr data,TW_CAPABILITY capability) {
			if(!SupportsExtImageInfo) {
				return Fail(Tw.TWCC_CAPUNSUPPORTED);
			}
			switch(msg) {
				case Tw.MSG_QUERYSUPPORT:
					WriteOneValue(data,capability,Tw.TWTY_INT32,Tw.TWQC_GET|Tw.TWQC_GETDEFAULT|Tw.TWQC_GETCURRENT);
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_GET:
				case Tw.MSG_GETCURRENT:
				case Tw.MSG_GETDEFAULT:
					WriteArray(data,capability,Tw.TWTY_UINT16,GetSupportedExtImageInfo());
					return Tw.TWRC_SUCCESS;
				case Tw.MSG_SET:
					CountFixedCapSet++;
					return Fail(State!=4 ? Tw.TWCC_SEQERROR : Tw.TWCC_BADVALUE);
			}
			return Fail(Tw.TWCC_CAPBADOPERATION);
		}

		private void WriteEnumeration(IntPtr data,TW_CAPABILITY capability,ushort itemType,List<int> listItems,int currentIndex) {
			int itemSize=TwContainer.ItemSize(itemType);
			IntPtr hContainer=_dsm.SourceAllocate(TwContainer.EnumItemListOffset+itemSize*listItems.Count);
			IntPtr pContainer=NativeMethods.GlobalLock(hContainer);
			Marshal.WriteInt16(pContainer,0,(short)itemType);
			Marshal.WriteInt32(pContainer,TwContainer.EnumNumItemsOffset,listItems.Count);
			Marshal.WriteInt32(pContainer,TwContainer.EnumCurrentIndexOffset,currentIndex);
			Marshal.WriteInt32(pContainer,TwContainer.EnumDefaultIndexOffset,0);
			WriteItems(pContainer,TwContainer.EnumItemListOffset,itemSize,listItems);
			NativeMethods.GlobalUnlock(hContainer);
			capability.ConType=Tw.TWON_ENUMERATION;
			capability.hContainer=hContainer;
			Marshal.StructureToPtr(capability,data,false);
		}

		private void WriteArray(IntPtr data,TW_CAPABILITY capability,ushort itemType,List<int> listItems) {
			int itemSize=TwContainer.ItemSize(itemType);
			IntPtr hContainer=_dsm.SourceAllocate(TwContainer.ArrayItemListOffset+itemSize*listItems.Count);
			IntPtr pContainer=NativeMethods.GlobalLock(hContainer);
			Marshal.WriteInt16(pContainer,0,(short)itemType);
			Marshal.WriteInt32(pContainer,TwContainer.ArrayNumItemsOffset,listItems.Count);
			WriteItems(pContainer,TwContainer.ArrayItemListOffset,itemSize,listItems);
			NativeMethods.GlobalUnlock(hContainer);
			capability.ConType=Tw.TWON_ARRAY;
			capability.hContainer=hContainer;
			Marshal.StructureToPtr(capability,data,false);
		}

		private static void WriteItems(IntPtr pContainer,int offset,int itemSize,List<int> listItems) {
			for(int i=0;i<listItems.Count;i++) {
				if(itemSize==2) {
					Marshal.WriteInt16(pContainer,offset+i*2,(short)listItems[i]);
				}
				else {
					Marshal.WriteInt32(pContainer,offset+i*4,listItems[i]);
				}
			}
		}

		private void WriteOneValue(IntPtr data,TW_CAPABILITY capability,ushort itemType,int value) {
			IntPtr hContainer=_dsm.SourceAllocate(TwContainer.OneValueSize);
			IntPtr pContainer=NativeMethods.GlobalLock(hContainer);
			Marshal.WriteInt16(pContainer,0,(short)itemType);
			Marshal.WriteInt32(pContainer,TwContainer.OneValueItemOffset,value);
			NativeMethods.GlobalUnlock(hContainer);
			capability.ConType=Tw.TWON_ONEVALUE;
			capability.hContainer=hContainer;
			Marshal.StructureToPtr(capability,data,false);
		}
		#endregion Capabilities

		#region Enable and disable
		///<summary>How many images the session takes before it ends by itself, or -1 when the operator ends it (section 5 and the
		///Mode setting of section 3).</summary>
		private int GetSessionLimit() {
			int xferCount=DictCaps[Tw.CAP_XFERCOUNT];
			if(Mode==FakeHelperMode.Single) {
				return 1;
			}
			if(Mode==FakeHelperMode.Multi && xferCount==1) {
				return -1;
			}
			return xferCount;
		}

		private ushort UserInterface(ushort msg,IntPtr data) {
			if(msg==Tw.MSG_ENABLEDS) {
				if(State!=4) {
					return Fail(Tw.TWCC_SEQERROR);
				}
				TW_USERINTERFACE userInterface=(TW_USERINTERFACE)Marshal.PtrToStructure(data,typeof(TW_USERINTERFACE));
				CountEnable++;
				LastShowUI=userInterface.ShowUI;//Ignored: the helper window is always shown (CAP_UICONTROLLABLE FALSE).
				_dsm.HwndParent=userInterface.hParent;
				if(DictCaps[CapRedeliver]==1) {
					return StartRedelivery();
				}
				if(EnableFails) {
					return Fail(Tw.TWCC_OPERATIONERROR);
				}
				//Every enable starts a new session with a fresh notification state and no end reason (sections 5 and 8).
				State=5;
				_queueDeviceEvents.Clear();
				foreach(uint code in ListDeviceEventsOnEnable.Where(x => ListDeviceEventsSelected.Contains((ushort)x))) {
					_queueDeviceEvents.Enqueue(code);
				}
				_isRunning=true;
				_listUndelivered.Clear();
				_notificationPending=Tw.MSG_NULL;
				_isEndNotificationPending=false;
				_isSpuriousPending=false;
				_hasRefusedOnce=false;
				_isLastDisableRefused=false;
				_endReason=0;
				_countEnded=0;
				_closeDueMs=-1;
				_forcedEndDueMs=-1;
				_endDueMs=-1;
				_colCursor=0;
				_isRedeliverySession=false;
				_listRedeliverable.Clear();//This session is now the most recent one (section 10.3).
				for(int i=0;i<ListExposures.Count;i++) {
					FakePage page=ListExposures[i];
					_dictCaptureIds[page]=page.CaptureId??("fake-"+CountEnable+"-"+(i+1));
					_dictSequences[page]=i+1;
				}
				int limit=GetSessionLimit();
				_isContinuous=DictCaps.ContainsKey(CapContinuous) && DictCaps[CapContinuous]==1;
				_listContinuousQueue.Clear();
				if(_isContinuous) {
					_listContinuousQueue.AddRange(ListExposures);
					_exposureDueMs=_dsm.NowMs+ContinuousIntervalMs;
					limit=-1;
				}
				else {
					_listUndelivered.AddRange(ListExposures);
				}
				if(limit>0 && _listUndelivered.Count>=limit) {
					_listUndelivered.RemoveRange(limit,_listUndelivered.Count-limit);
					_endReasonScheduled=0;//Ends by itself after its count.
					_endDueMs=_dsm.NowMs+EndAfterMs;
				}
				else if(End!=FakeHelperEnd.Never) {
					_endReasonScheduled=End==FakeHelperEnd.Fail ? EndCode : (ushort)0;
					_endDueMs=_dsm.NowMs+EndAfterMs;
				}
				Reschedule();
				ActionOnEnable?.Invoke();
				if(_endDueMs>=0 && EndAfterMs==0) {
					_dsm.WakeHostNow();
				}
				return EnableReturnsCheckStatus ? Tw.TWRC_CHECKSTATUS : Tw.TWRC_SUCCESS;
			}
			if(msg==Tw.MSG_DISABLEDS) {
				return Disable();
			}
			if(msg==MsgEnableDsUiOnly) {
				return Fail(Tw.TWCC_CAPUNSUPPORTED);
			}
			return Fail(Tw.TWCC_BADPROTOCOL);
		}

		///<summary>Section 7 without safe disable. With it, the table of twain-contract 1.1 (main 2c96a4d) section 10.2, checked in this order:
		///- State 7 after TWRC_XFERDONE: TWCC_SEQERROR, and nothing changes: the host has the image and sends MSG_ENDXFER first, so it is
		///  never offered twice. This answer is not counted as a refused disable (the way out stays as it was). That cannot matter: before
		///  a disable can succeed the host ends the transfer with MSG_ENDXFER, which clears the refusal, or MSG_RESET, which leaves nothing
		///  undelivered.
		///- The host's way out: the previous MSG_DISABLEDS was refused with no MSG_ENDXFER since, and the helper has ended and its
		///  notification was delivered (the MSG_XFERREADY sent again after an images-pending refusal is not that notification). Succeeds;
		///  undelivered images stay with the source for redelivery (section 10.3).
		///- Images offered but not transferred (state 6, or state 7 with the transfer unfinished, which is reset so that the image is ready
		///  again from its start, state 6): CodeDisableImagesPending, and MSG_XFERREADY is sent again.
		///- The helper running: asked to close (CloseDelayMs; ForcedEndMs later the source ends it), and CodeDisableClosing at once. Every
		///  further disable until its notification is refused the same way.
		///- The helper ended, its notification not delivered yet: CodeDisableClosing; the notification follows.
		///- Nothing running, nothing undelivered: succeeds at once.</summary>
		private ushort Disable() {
			if(State<5) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			if(DictCaps[CapSafeDisable]==0) {
				EndWithoutSafeDisable();//Accepted in states 5, 6 and 7.
				return Tw.TWRC_SUCCESS;
			}
			if(State==7 && _isCurrentTransferred) {
				return Fail(Tw.TWCC_SEQERROR);//Not Refuse: the way out stays as it was.
			}
			if(_isLastDisableRefused && !_isRunning && !_isEndNotificationPending) {
				//The host's way out; undelivered images stay with the source.
				CountKeptForRedelivery+=_listUndelivered.Count;
				AddRedeliverable(_listUndelivered);
				_listUndelivered.Clear();
				FinishDisable();
				return Tw.TWRC_SUCCESS;
			}
			if(State>=6) {
				if(State==7) {
					//The unfinished transfer is reset: the image is ready again, from its first row.
					State=6;
					_rowCursor=0;
					_colCursor=0;
				}
				_notificationPending=Tw.MSG_XFERREADY;//Images offered but not transferred: refused, and offered again.
				_dsm.WakeHostNow();
				return Refuse(CodeDisableImagesPending);
			}
			if(_isRunning) {
				if(_closeDueMs<0 && _forcedEndDueMs<0) {
					long now=_dsm.NowMs;
					if(!IgnoresCloseRequest) {
						_closeDueMs=now+CloseDelayMs;
					}
					_forcedEndDueMs=now+ForcedEndMs;
					Reschedule();
				}
				return Refuse(CodeDisableClosing);
			}
			if(_isEndNotificationPending) {
				return Refuse(CodeDisableClosing);//The helper has ended and its notification follows.
			}
			FinishDisable();//Nothing running and nothing undelivered.
			return Tw.TWRC_SUCCESS;
		}

		///<summary>Section 10.3: an enable with the redelivery capability TRUE starts no capture and no sensor software; it offers the
		///undelivered images of the most recent session (XFERREADY, then all of them whatever CAP_XFERCOUNT says), or ends with MSG_CLOSEDSREQ
		///and CodeNothingToRedeliver. The capability is FALSE again afterwards, unless RedeliverKeptUntilClose.</summary>
		private ushort StartRedelivery() {
			CountRedeliveryEnables++;
			if(!RedeliverKeptUntilClose) {
				DictCaps[CapRedeliver]=0;
			}
			State=5;
			_isRunning=false;
			_isRedeliverySession=true;
			_isContinuous=false;
			_listUndelivered.Clear();
			_listUndelivered.AddRange(_listRedeliverable);
			_isSpuriousPending=false;
			_hasRefusedOnce=false;
			_isLastDisableRefused=false;
			_countEnded=0;
			_colCursor=0;
			_endDueMs=-1;
			_closeDueMs=-1;
			_forcedEndDueMs=-1;
			_notificationPending=_listUndelivered.Count>0 ? Tw.MSG_XFERREADY : Tw.MSG_CLOSEDSREQ;
			_isEndNotificationPending=true;//No sensor software runs; this is the enable's one notification.
			_endReason=_listUndelivered.Count>0 ? (ushort)0 : CodeNothingToRedeliver;
			ActionOnEnable?.Invoke();
			_dsm.WakeHostNow();
			return Tw.TWRC_SUCCESS;
		}

		private ushort Refuse(ushort code) {
			_isLastDisableRefused=true;
			if(SpuriousXferReadyAfterRefusal && !_hasRefusedOnce) {
				_isSpuriousPending=true;
				_dsm.WakeHostNow();
			}
			_hasRefusedOnce=true;
			return Fail(code);
		}

		///<summary>DAT_DEVICEEVENT / MSG_GET: the event just reported with MSG_DEVICEEVENT (its Event field; the rest stays zero).</summary>
		private ushort DeviceEvent(ushort msg,IntPtr data) {
			if(!SupportsDeviceEvents || msg!=Tw.MSG_GET) {
				return Fail(Tw.TWCC_BADPROTOCOL);
			}
			if(_deviceEventCurrent==0) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			Marshal.WriteInt32(data,0,(int)_deviceEventCurrent);
			_deviceEventCurrent=0;
			return Tw.TWRC_SUCCESS;
		}

		///<summary>Returns a pending notification (section 5), whatever message the host passes.</summary>
		private ushort ProcessEvent(IntPtr data) {
			TW_EVENT twEvent=(TW_EVENT)Marshal.PtrToStructure(data,typeof(TW_EVENT));
			twEvent.TWMessage=Tw.MSG_NULL;
			ushort rc=Tw.TWRC_NOTDSEVENT;
			if(_queueDeviceEvents.Count>0 && State>=5) {
				//Device events come first (section 10.6); the notification waits for the next message.
				_deviceEventCurrent=_queueDeviceEvents.Dequeue();
				twEvent.TWMessage=Tw.MSG_DEVICEEVENT;
				Marshal.StructureToPtr(twEvent,data,false);
				_dsm?.WakeHostNow();
				return Tw.TWRC_DSEVENT;
			}
			if(_isSpuriousPending && State==5) {
				_isSpuriousPending=false;
				twEvent.TWMessage=Tw.MSG_XFERREADY;//Nothing is offered: the state stays 5 and the pending count 0.
				rc=Tw.TWRC_DSEVENT;
			}
			else if(_notificationPending!=Tw.MSG_NULL && State>=5) {
				twEvent.TWMessage=_notificationPending;
				if(_notificationPending==Tw.MSG_XFERREADY && State==5) {
					State=6;
					_isCurrentTransferred=false;
					_rowCursor=0;
				}
				_notificationPending=Tw.MSG_NULL;
				_isEndNotificationPending=false;
				rc=Tw.TWRC_DSEVENT;
			}
			Marshal.StructureToPtr(twEvent,data,false);
			return rc;
		}
		#endregion Enable and disable

		#region Transfers
		private FakePage CurrentPage => State>=6 && _listUndelivered.Count>0 ? _listUndelivered[0] : null;

		private ushort PendingXfers(ushort msg,IntPtr data) {
			short count;
			switch(msg) {
				case Tw.MSG_GET:
					if(State<4) {
						return Fail(Tw.TWCC_SEQERROR);
					}
					//The images not yet transferred, excluding one in transfer; 0 before the notification.
					count=(short)(State>=6 ? _listUndelivered.Count-(State==7 ? 1 : 0) : 0);
					break;
				case Tw.MSG_ENDXFER:
					if(State<6) {
						return Fail(Tw.TWCC_SEQERROR);
					}
					if(_listUndelivered.Count>0) {
						FakePage pageEnded=_listUndelivered[0];
						if(State==7 && _isCurrentTransferred) {
							CountDelivered++;
							ListDeliveredCaptureIds.Add(GetCaptureId(pageEnded));
							_listRedeliverable.Remove(pageEnded);
						}
						else {
							CountKeptForRedelivery++;//Its transfer failed or was abandoned: it stays undelivered.
							AddRedeliverable(new[] { pageEnded });
						}
						_listUndelivered.RemoveAt(0);
						_countEnded++;
					}
					if(FailReadAtImage>=2 && _countEnded==FailReadAtImage-1 && _listUndelivered.Count>0) {
						//The next image cannot be read: MSG_ENDXFER returns 0 and the rest of the batch is not delivered (sections 5, 9).
						CountKeptForRedelivery+=_listUndelivered.Count;
						AddRedeliverable(_listUndelivered);
						_listUndelivered.Clear();
					}
					_isLastDisableRefused=false;
					_isCurrentTransferred=false;
					_rowCursor=0;
					_colCursor=0;
					count=(short)_listUndelivered.Count;
					State=count>0 ? 6 : 5;//With 0 left it waits in state 5 for MSG_DISABLEDS; it never starts another session.
					if(count==0 && LateExposure!=null && !_isContinuous && !_isRedeliverySession) {
						_pageLate=LateExposure;
						LateExposure=null;
						_dictCaptureIds[_pageLate]=_pageLate.CaptureId??("fake-"+CountEnable+"-late");
						_isRunning=true;//Still reading out the late exposure.
					}
					if(count==0 && _isContinuous && SpuriousXferReadyAfterEachImage) {
						_isSpuriousPending=true;
						_dsm.WakeHostNow();
					}
					break;
				case Tw.MSG_RESET:
					if(State<6) {
						return Fail(Tw.TWCC_SEQERROR);
					}
					CountKeptForRedelivery+=_listUndelivered.Count;
					AddRedeliverable(_listUndelivered);
					_listUndelivered.Clear();
					count=0;
					State=5;
					break;
				default:
					return Fail(Tw.TWCC_BADPROTOCOL);
			}
			TW_PENDINGXFERS pending=new TW_PENDINGXFERS { Count=count,EOJ=0 };
			Marshal.StructureToPtr(pending,data,false);
			return Tw.TWRC_SUCCESS;
		}

		private ushort SetupMemXfer(IntPtr data) {
			if(State<4) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			FakePage page=CurrentPage??(ListExposures.Count>0 ? ListExposures[0] : null);
			page=page==null ? null : Delivered(page);
			uint row=(uint)(page==null ? 1300 : page.Width*(page.BitsPerPixel/8)+MemoryRowPadding);
			uint whole=row*(uint)(page==null ? 1800 : page.Height);
			Marshal.StructureToPtr(new TW_SETUPMEMXFER { MinBufSize=row,MaxBufSize=whole,Preferred=Math.Min(whole,row*64) },data,false);
			return Tw.TWRC_SUCCESS;
		}

		///<summary>Section 6.2: with ICAP_BITDEPTH 16 (or another depth above 8, not contract behaviour), the image's 16-bit original; an image
		///without one is delivered as 8-bit.</summary>
		private FakePage Delivered(FakePage page) {
			return DictCaps.ContainsKey(IcapBitDepth) && DictCaps[IcapBitDepth]>8 && page.Original16!=null ? page.Original16 : page;
		}

		public string GetCaptureId(FakePage page) {
			string captureId;
			return _dictCaptureIds.TryGetValue(page,out captureId) ? captureId : (page.CaptureId??"fake-unknown");
		}

		///<summary>Section 6.3: the capture metadata of the image, or FakePage.MetadataJson.</summary>
		public string GetMetadataJson(FakePage page) {
			if(page.MetadataJson!=null) {
				return page.MetadataJson;
			}
			bool is16=Delivered(page).BitsPerPixel==16;
			int sequence;
			_dictSequences.TryGetValue(page,out sequence);
			return "{\"schema\":\"capture-metadata/1\",\"manufacturer\":\"Fake\",\"model\":null,\"serial\":\"FAKE-0001\","
				+"\"captureId\":\""+GetCaptureId(page)+"\",\"sequence\":"+sequence+",\"acquiredAt\":\"2026-10-31T10:00:00.000+01:00\","
				+"\"pixelSpacingMm\":[0.02,0.02],\"bitsStored\":"+(is16 ? 16 : 8)+",\"effectiveBits\":null,"
				+"\"byteOrder\":"+(is16 ? "\"LE\"" : "null")+",\"photometric\":\"MONOCHROME2\","
				+"\"window\":"+(is16 ? "{\"low\":100,\"high\":4000}" : "null")+",\"rendering\":\""+(is16 ? "original" : "vendor8")+"\","
				+"\"detectorType\":null,\"configuredExposure\":null,\"redelivered\":"+(_isRedeliverySession ? "true" : "false")+","
				+"\"dsVersion\":\"Fake 1.1 \u00e9\","+GetDisplayMemberJson(page,is16)+"\"vendor\":{}}";
		}

		///<summary>IMG-DISP: the metadata's display member and a comma, or "" when the build has no display item.</summary>
		private string GetDisplayMemberJson(FakePage page,bool is16) {
			if(DisplayMemberJson!=null) {
				return "\"display\":"+DisplayMemberJson+",";
			}
			if(DisplayItem==null) {
				return "";
			}
			if(!is16) {
				return "\"display\":null,";
			}
			FakePage page16=Delivered(page);
			bool isExchanged=DisplayRotate==90 || DisplayRotate==270;
			string adjustments=DisplayRotate==0 && DisplayFlip=="none" ? ""
				: ",\"adjustments\":{\"rotate\":"+DisplayRotate+",\"flip\":\""+DisplayFlip+"\",\"sharpen\":2}";
			return "\"display\":{\"item\":"+DisplayItem.Value+",\"rendering\":\""+DisplayRendering+"\",\"width\":"+(isExchanged ? page16.Height : page16.Width)
				+",\"height\":"+(isExchanged ? page16.Width : page16.Height)+adjustments+"},";
		}

		///<summary>The display image of page: its 8-bit rendering's DIB, rotated and mirrored as DisplayRotate and DisplayFlip say, with the
		///resolution the 16-bit image has.</summary>
		public byte[] MakeDisplayDib(FakePage page) {
			if(FuncDisplayDib!=null) {
				return FuncDisplayDib(page);
			}
			FakePage page16=Delivered(page);
			return MakeGrayDib(page16.Width,page16.Height,page16.Dpi,DisplayRotate,DisplayFlip,(x,y) => page.TwainRows==null || page.BitsPerPixel!=8
				? (byte)(x+y) : page.TwainRows[y%page.Height][x%page.Width]);
		}

		///<summary>A bottom-up 8-bit DIB with the ascending grey palette of an image width x height, rotated clockwise by rotate and then mirrored.</summary>
		public static byte[] MakeGrayDib(int width,int height,double dpi,int rotate,string flip,Func<int,int,byte> sampleAt) {
			bool isExchanged=rotate==90 || rotate==270;
			int widthOut=isExchanged ? height : width;
			int heightOut=isExchanged ? width : height;
			int stride=Imaging.DibImage.GetStride(widthOut,8);
			byte[] pixels=new byte[stride*heightOut];
			for(int y=0;y<heightOut;y++) {
				for(int x=0;x<widthOut;x++) {
					int xs=x;
					int ys=y;
					if(flip=="h" || flip=="both") {
						xs=widthOut-1-xs;
					}
					if(flip=="v" || flip=="both") {
						ys=heightOut-1-ys;
					}
					int xSource;
					int ySource;
					switch(rotate) {
						case 90: xSource=ys; ySource=height-1-xs; break;
						case 180: xSource=width-1-xs; ySource=height-1-ys; break;
						case 270: xSource=width-1-ys; ySource=xs; break;
						default: xSource=xs; ySource=ys; break;
					}
					pixels[(heightOut-1-y)*stride+x]=sampleAt(xSource,ySource);
				}
			}
			int ppm=Imaging.DibImage.DpiToPelsPerMeter(dpi);
			return Imaging.DibImage.Create(widthOut,heightOut,8,Imaging.DibImage.CreateGrayPalette(256,false),pixels,ppm,ppm).Data;
		}

		///<summary>Section 6.3: answers in state 7 only, after TWRC_XFERDONE and before MSG_ENDXFER, with ICAP_EXTIMAGEINFO TRUE; otherwise
		///TWCC_SEQERROR. Items it does not have get TWRC_INFONOTSUPPORTED. Handles come from SourceAllocate (section 6.4).</summary>
		private ushort ExtImageInfo(IntPtr data) {
			if(!SupportsExtImageInfo) {
				return Fail(Tw.TWCC_BADPROTOCOL);
			}
			FakePage page=CurrentPage;
			if(State!=7 || !_isCurrentTransferred || page==null || DictCaps[IcapExtImageInfo]!=1) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			int numInfos=Marshal.ReadInt32(data,0);
			bool isDisplayAsked=false;
			for(int i=0;i<numInfos;i++) {
				TW_INFO infoAsked=(TW_INFO)Marshal.PtrToStructure(new IntPtr(data.ToInt64()+TwExtImageInfo.GetInfoOffset(i)),typeof(TW_INFO));
				isDisplayAsked|=DisplayItem!=null && infoAsked.InfoID==DisplayItem.Value;
			}
			if(isDisplayAsked) {
				CountDisplayCalls++;
				if(DisplayFailCondition!=0) {
					return Fail(DisplayFailCondition);
				}
			}
			CountExtImageInfo++;
			for(int i=0;i<numInfos;i++) {
				IntPtr pInfo=new IntPtr(data.ToInt64()+TwExtImageInfo.GetInfoOffset(i));
				TW_INFO info=(TW_INFO)Marshal.PtrToStructure(pInfo,typeof(TW_INFO));
				info.ReturnCode=Tw.TWRC_SUCCESS;
				info.NumItems=1;
				int sequence;
				_dictSequences.TryGetValue(page,out sequence);
				if(DisplayItem!=null && info.InfoID==DisplayItem.Value) {
					AnswerDisplayItem(page,ref info);
					Marshal.StructureToPtr(info,pInfo,false);
					continue;
				}
				switch(info.InfoID) {
					case TweiDocumentNumber:
					case TweiPageNumber:
						info.ItemType=Tw.TWTY_UINT32;
						info.Item=new IntPtr(1);
						break;
					case TweiFrameNumber:
						info.ItemType=Tw.TWTY_UINT32;
						info.Item=new IntPtr(sequence);
						break;
					case TweiPixelFlavor:
						info.ItemType=Tw.TWTY_UINT16;
						info.Item=new IntPtr(Tw.TWPF_CHOCOLATE);
						break;
					case TweiCamera:
						info.ItemType=Tw.TWTY_STR255;
						info.Item=_dsm.SourceAllocate(256);
						break;
					case TweiFrame:
						info.ItemType=Tw.TWTY_FRAME;
						info.Item=_dsm.SourceAllocate(16);
						break;
					case TweiTwainDirectMetadata:
						if(MetadataReturnCode!=Tw.TWRC_SUCCESS) {
							info.ReturnCode=MetadataReturnCode;
							info.ItemType=0;
							info.NumItems=0;
							info.Item=IntPtr.Zero;
							break;
						}
						byte[] bytes=Encoding.UTF8.GetBytes(GetMetadataJson(page)+"\0");
						IntPtr handle=_dsm.SourceAllocate(bytes.Length);
						IntPtr p=NativeMethods.GlobalLock(handle);
						Marshal.Copy(bytes,0,p,bytes.Length);
						NativeMethods.GlobalUnlock(handle);
						info.ItemType=Tw.TWTY_HANDLE;
						info.Item=handle;
						break;
					default:
						info.ReturnCode=Tw.TWRC_INFONOTSUPPORTED;
						info.ItemType=0;
						info.NumItems=0;
						info.Item=IntPtr.Zero;
						break;
				}
				Marshal.StructureToPtr(info,pInfo,false);
			}
			return Tw.TWRC_SUCCESS;
		}

		///<summary>IMG-DISP, section 3: at 16 bits the display image in a new handle on every call (DSM_MemAllocate when the DSM supplied its entry
		///points, else GlobalAlloc(GHND): SourceAllocate); TWRC_DATANOTAVAILABLE at 8 bits; the script's other answers for the refusal tests.</summary>
		private void AnswerDisplayItem(FakePage page,ref TW_INFO info) {
			bool is16=Delivered(page).BitsPerPixel==16;
			ushort returnCode=!is16 && DisplayReturnCode==Tw.TWRC_SUCCESS ? Tw.TWRC_DATANOTAVAILABLE : DisplayReturnCode;
			if(returnCode!=Tw.TWRC_SUCCESS) {
				info.ReturnCode=returnCode;
				info.ItemType=0;
				info.NumItems=0;
				info.Item=IntPtr.Zero;
				if(DisplayHandleInNonSuccessItem) {
					IntPtr handleStray=_dsm.SourceAllocate(64);
					ListDisplayHandlesNotHandedOver.Add(handleStray);
					info.Item=handleStray;
				}
				return;
			}
			info.ItemType=DisplayItemType;
			info.NumItems=DisplayNumItems;
			if(DisplayItemType!=Tw.TWTY_HANDLE) {
				info.Item=new IntPtr(1);
				if(TwExtImageInfo.IsItemHandle(DisplayItemType,DisplayNumItems)) {
					info.Item=_dsm.SourceAllocate(64);
					ListDisplayHandles.Add(info.Item);
				}
				return;
			}
			byte[] dib=MakeDisplayDib(page);
			IntPtr handle=_dsm.SourceAllocate(Math.Max(1,dib.Length-DisplayBlockShortBy));
			IntPtr p=NativeMethods.GlobalLock(handle);
			Marshal.Copy(dib,0,p,Math.Max(1,dib.Length-DisplayBlockShortBy));
			NativeMethods.GlobalUnlock(handle);
			ListDisplayHandles.Add(handle);
			info.Item=handle;
		}

		private ushort ImageInfo(IntPtr data) {
			FakePage page=CurrentPage;
			if(page==null) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			page=Delivered(page);
			TW_IMAGEINFO imageInfo=new TW_IMAGEINFO();
			imageInfo.XResolution=TW_FIX32.FromDouble(page.Dpi);
			imageInfo.YResolution=TW_FIX32.FromDouble(page.Dpi);
			imageInfo.ImageWidth=page.WidthAnnounced!=0 ? page.WidthAnnounced : page.Width;
			imageInfo.ImageLength=page.HeightAnnounced!=0 ? page.HeightAnnounced : page.Height;
			imageInfo.SamplesPerPixel=1;
			imageInfo.BitsPerSample=new short[8];
			imageInfo.BitsPerSample[0]=(short)page.BitsPerPixel;
			imageInfo.BitsPerPixel=(short)page.BitsPerPixel;
			if(page.BitsPerPixel==16 && DictCaps.ContainsKey(IcapBitDepth) && DictCaps[IcapBitDepth]==14) {
				imageInfo.BitsPerSample[0]=(short)BitsPerSampleAt14;
				imageInfo.BitsPerPixel=(short)BitsPerPixelAt14;
			}
			imageInfo.PixelType=(short)Tw.TWPT_GRAY;
			imageInfo.Compression=page.BitsPerPixel==16 ? CompressionAbove8Bits : Tw.TWCP_NONE;
			Marshal.StructureToPtr(imageInfo,data,false);
			return Tw.TWRC_SUCCESS;
		}

		private ushort NativeXfer(IntPtr data) {
			ActionOnTransfer?.Invoke();
			FakePage page=CurrentPage;
			if(page==null || State!=6) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			if(page.FailCondition!=0) {
				return Fail(page.FailCondition);//Generic-source behaviour (FakePage.FailCondition); the contract's read failure is FailReadAtImage.
			}
			IntPtr hDib=_dsm.SourceAllocate(page.NativeDib.Length-page.NativeBytesMissing);
			IntPtr pDib=NativeMethods.GlobalLock(hDib);
			Marshal.Copy(page.NativeDib,0,pDib,page.NativeDib.Length-page.NativeBytesMissing);
			NativeMethods.GlobalUnlock(hDib);
			Marshal.WriteIntPtr(data,hDib);
			State=7;
			_isCurrentTransferred=true;
			return Tw.TWRC_XFERDONE;
		}

		///<summary>Memory transfer: chunky, top-down, unpadded rows, as many whole rows per call as fit (sections 6.1, 6.2: 2 bytes per sample
		///at 16 bits, little-endian). MemoryRowPadding and MemoryColumnsPerStrip (not contract behaviour) pad the rows and cut them into tiles.</summary>
		private ushort MemXfer(IntPtr data) {
			ActionOnTransfer?.Invoke();
			FakePage page=CurrentPage;
			if(page==null) {
				return Fail(Tw.TWCC_SEQERROR);
			}
			if(page.FailCondition!=0) {
				return Fail(page.FailCondition);//Generic-source behaviour (FakePage.FailCondition); the contract's read failure is FailReadAtImage.
			}
			page=Delivered(page);
			if(page.IsBrokenOff && _rowCursor>=page.RowsSent) {
				return page.IsBrokenOffByCancel ? Tw.TWRC_CANCEL : Fail(page.BreakOffCondition);
			}
			TW_IMAGEMEMXFER xfer=(TW_IMAGEMEMXFER)Marshal.PtrToStructure(data,typeof(TW_IMAGEMEMXFER));
			int heightSent=page.RowsSent<0 ? page.Height : page.RowsSent;
			int bytesPerPixel=page.BitsPerPixel/8;
			int columnsTile=MemoryColumnsPerStrip>0 ? Math.Min(MemoryColumnsPerStrip,page.Width) : page.Width;
			int columns=Math.Min(columnsTile,page.Width-_colCursor);
			int bytesTile=columns*bytesPerPixel;
			int bytesPerRow=bytesTile+MemoryRowPadding;
			if(_colCursor==0) {
				int rowsFitBand=(int)(xfer.Memory.Length/(uint)(columnsTile*bytesPerPixel+MemoryRowPadding));
				if(rowsFitBand<1) {
					return Fail(Tw.TWCC_BADVALUE);
				}
				_bandRows=Math.Min(Math.Min(rowsFitBand,MemoryRowsPerStrip>0 ? MemoryRowsPerStrip : int.MaxValue),heightSent-_rowCursor);
			}
			int rows=_bandRows;
			if(xfer.Memory.Length<(uint)(rows*bytesPerRow)) {
				return Fail(Tw.TWCC_BADVALUE);
			}
			byte[] strip=new byte[rows*bytesPerRow];
			for(int r=0;r<rows;r++) {
				Buffer.BlockCopy(page.TwainRows[_rowCursor+r],_colCursor*bytesPerPixel,strip,r*bytesPerRow,bytesTile);
				for(int b=bytesTile;b<bytesPerRow;b++) {
					strip[r*bytesPerRow+b]=0xEE;
				}
			}
			int sizeWritten=strip.Length-(_rowCursor+rows>=heightSent ? page.RowsNotWritten*bytesPerRow : 0);
			Marshal.Copy(strip,0,xfer.Memory.TheMem,sizeWritten);
			xfer.Compression=Tw.TWCP_NONE;
			xfer.BytesPerRow=(uint)bytesPerRow;
			xfer.Columns=(uint)columns;
			xfer.Rows=(uint)rows;
			xfer.XOffset=(uint)_colCursor;
			xfer.YOffset=(uint)_rowCursor;
			xfer.BytesWritten=(uint)sizeWritten;
			Marshal.StructureToPtr(xfer,data,false);
			_colCursor+=columns;
			if(_colCursor>=page.Width) {
				_colCursor=0;
				_rowCursor+=rows;
			}
			State=7;
			if(_rowCursor>=heightSent && !page.IsBrokenOff) {
				_isCurrentTransferred=true;
				return Tw.TWRC_XFERDONE;
			}
			return Tw.TWRC_SUCCESS;
		}
		#endregion Transfers
	}
}
