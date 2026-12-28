// What a sensor or a camera would have given, made up here, for the actions of the Images area: 8-bit and 16-bit X-rays, and a capture that was kept on the computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ImagingCapture.Recovery;
using ImagingCapture.Save;
using ImagingCapture.Session;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Config;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.ImagesModule;

namespace ApiTrialTests.Actions {
	public static class ImagesCaptureParts {
		private const int WIDTH=120;
		private const int HEIGHT=90;
		public const string DEVICE="Example sensor";

		///<summary>Yesterday at ten, when every image was taken.</summary>
		public static DateTime Taken => DateTime.Today.AddDays(-1).AddHours(10);

		///<summary>A capture session of its own for each action: an image is filed by its session and its place in it, once for good.</summary>
		public static Guid GetSession(int number) {
			return new Guid(number,0x1111,0x4b2c,0x9d,0x3e,0x01,0x23,0x45,0x67,0x89,0xab);
		}

		#region Images
		///<summary>An uncompressed grey bitmap without its file header, as TWAIN gives it.</summary>
		private static byte[] MakeDib(int width,int height,Func<int,int,byte> funcGrey) {
			using MemoryStream memoryStream=new MemoryStream();
			using BinaryWriter binaryWriter=new BinaryWriter(memoryStream);
			foreach(int value in new[] { 40,width,height }) {
				binaryWriter.Write(value);
			}
			binaryWriter.Write((ushort)1);
			binaryWriter.Write((ushort)8);
			foreach(int value in new[] { 0,0,50000,50000,256,0 }) {
				binaryWriter.Write(value);
			}
			for(int i=0;i<256;i++) {
				binaryWriter.Write(new[] { (byte)i,(byte)i,(byte)i,(byte)0 });
			}
			for(int y=height-1;y>=0;y--) {
				for(int x=0;x<(width+3)/4*4;x++) {
					binaryWriter.Write(x<width ? funcGrey(x,y) : (byte)0);
				}
			}
			return memoryStream.ToArray();
		}

		private static byte GetGrey(int x,int y) {
			return (byte)(20+x+y);
		}

		private static string GetMetadata(string captureId,int sequence) {
			return "{\"schema\":\"capture-metadata/1\",\"manufacturer\":\"Example Imaging\",\"model\":null,\"serial\":\"SN-000123\",\"captureId\":\""+captureId+"\",\"sequence\":"
				+sequence.ToString(CultureInfo.InvariantCulture)+",\"acquiredAt\":\""+GetTime(Taken)+"\",\"pixelSpacingMm\":[0.02,0.02]";
		}

		private static string GetTime(DateTime dateTime) {
			return dateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz",CultureInfo.InvariantCulture);
		}

		public static AcquiredImage MakeImage8() {
			return new AcquiredImage { Width=WIDTH,Height=HEIGHT,BitsPerPixel=8,BitsPerSample=8,PixelType=AcquiredImage.PixelTypeGray,PixelFlavor=AcquiredImage.PixelFlavorChocolate,XDpi=1270,YDpi=1270,
				Dib=MakeDib(WIDTH,HEIGHT,GetGrey),MetadataJson=GetMetadata("trial-8",1)+"}",ReceivedAt=Taken,EnableId=1,IndexInEnable=1,Kind=AcquiredImageKind.Normal,RequestedBits=8,
				TransferMechanism=TwainTransferMechanism.Native,SourceName="Example Sensor DS" };
		}

		public static AcquiredImage MakeImage16() {
			ushort[] arraySamples=new ushort[WIDTH*HEIGHT];
			for(int i=0;i<arraySamples.Length;i++) {
				arraySamples[i]=(ushort)(300+(i%WIDTH)*12+(i/WIDTH)*20);
			}
			return new AcquiredImage { Width=WIDTH,Height=HEIGHT,BitsPerPixel=16,BitsPerSample=16,PixelType=AcquiredImage.PixelTypeGray,PixelFlavor=AcquiredImage.PixelFlavorChocolate,XDpi=1270,
				YDpi=1270,Gray16=arraySamples,ByteOrder16=TwainByteOrder.LE,MetadataJson=GetMetadata("trial-16",2)+",\"bitsStored\":16,\"effectiveBits\":12,\"byteOrder\":\"LE\","
				+"\"photometric\":\"MONOCHROME2\",\"window\":{\"low\":100,\"high\":4000},\"rendering\":\"original\",\"redelivered\":false,\"dsVersion\":\"1.1.0\"}",ReceivedAt=Taken,EnableId=2,
				IndexInEnable=1,Kind=AcquiredImageKind.Normal,RequestedBits=16,BitDepthInEffect=16,TransferMechanism=TwainTransferMechanism.Memory,SourceName="Example Sensor DS" };
		}

		///<summary>With the picture that the sensor's software made of it for the screen.</summary>
		public static AcquiredImage MakeImage16WithDisplay() {
			AcquiredImage acquiredImage=MakeImage16();
			acquiredImage.DisplayDib=MakeDib(WIDTH,HEIGHT,(x,y) => (byte)(255-GetGrey(x,y)));
			acquiredImage.DisplayRenderingStatus=DisplayRenderingStatus.Received;
			acquiredImage.DisplayRendering="vendor8-hd";
			acquiredImage.DisplayAdjustments="sharpen=2";
			return acquiredImage;
		}
		#endregion Images

		#region The capture session
		public static RadiographSaveRequest MakeRequest(TrialContext trialContext,int session,AcquiredImage acquiredImage,RadiographTarget radiographTarget) {
			Patient patient=GetPatient(trialContext);
			return new RadiographSaveRequest { Image=acquiredImage,Patient=patient,DocCategory=ImagesActions.CATEGORY,ProvNum=patient.PriProv,Target=radiographTarget,
				Is16BitAllowed=acquiredImage.IsGray16,SessionGuid=GetSession(session),DeviceDescription=DEVICE,CaptureKey=CaptureKeys.Of(GetSession(session),acquiredImage) };
		}

		public static RadiographTarget GetSlot(TrialContext trialContext,string slot) {
			return new RadiographTarget { Mount=Mounts.GetByNum(trialContext.Keys["mount"]),MountItem=MountItems.GetOne(trialContext.Keys[slot]) };
		}

		///<summary>As the session does with an image that arrives.</summary>
		public static void Take(TrialContext trialContext,RadiographSaveRequest radiographSaveRequest) {
			RadiographSaveResult radiographSaveResult=new RadiographImport(new OdRadiographStore(),() => DateTime.Now).Save(radiographSaveRequest);
			trialContext.Say("Saved",radiographSaveResult.IsSaved);
			trialContext.Say("Not saved because",radiographSaveResult.Error);
			trialContext.Say("With its original",radiographSaveResult.IsPair);
			foreach(string warning in radiographSaveResult.ListWarnings) {
				trialContext.Say("Warning",warning);
			}
			if(radiographSaveResult.Document!=null) {
				trialContext.SayKey("Image","document",radiographSaveResult.Document.DocNum);
			}
		}

		///<summary>The program's controller of a session, without a sensor and before its first image. mountDef: the layout that the mount was made from in this session.</summary>
		public static CaptureSessionController MakeController(TrialContext trialContext,int session,long mountItemNumRetake=0,MountDef? mountDef=null) {
			Mount mount=Mounts.GetByNum(trialContext.Keys["mount"]);
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			return new CaptureSessionController(new CaptureSessionSetup { Patient=GetPatient(trialContext),Mount=mount,MountDef=mountDef,
				MountSlots=new MountSlots(mount,listMountItems,Documents.GetDocumentsForMountItems(listMountItems)),RetakeMountItemNum=mountItemNumRetake,
				ImagingDevice=new ImagingDevice { Description=DEVICE },CategoryDefNum=ImagesActions.CATEGORY,ComputerName=CodeBase.ODEnvironment.MachineName,SessionGuid=GetSession(session) },
				new CaptureSessionServices { Store=new OdCaptureSessionStore(),RadiographStore=new OdRadiographStore() },new AtOnce());
		}

		///<summary>Everything at once, in order: there is no sensor to wait for.</summary>
		private sealed class AtOnce:ICaptureDispatcher {
			public void Post(Action action) {
				action();
			}

			public void RunInBackground(Action action) {
				action();
			}
		}
		#endregion The capture session

		#region Unassigned captures
		public static CaptureRecoveryFiler MakeFiler(TrialContext trialContext) {
			return new CaptureRecoveryFiler(new CaptureRecoveryServices { Store=new OdCaptureRecoveryStore(),RadiographStore=new OdRadiographStore(),FileStore=MakeFileStore(trialContext),
				FuncNow=() => Taken.AddHours(1),FuncLoadConfig=() => LocalCaptureConfig.Load((string?)null),FuncGetComputerName=() => "TRIAL",ActionWriteLog=x => { } });
		}

		private static CaptureFileStore MakeFileStore(TrialContext trialContext) {
			return CaptureFileStore.CreateForFolder(trialContext.Folder,() => Taken.AddHours(1));
		}

		///<summary>An 8-bit image for the first patient's second slot that the session put aside, in the action's folder.</summary>
		public static CaptureFileEntry KeepUnassigned(TrialContext trialContext,int session) {
			string folder=Path.Combine(trialContext.Folder,"Capture","quarantine",GetSession(session).ToString("D"));
			Directory.CreateDirectory(folder);
			string path=Path.Combine(folder,Taken.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)+"-000001-abcd");
			byte[] arrayDib=MakeDib(WIDTH,HEIGHT,GetGrey);
			using(BinaryWriter binaryWriter=new BinaryWriter(File.Create(path+".bmp"))) {
				binaryWriter.Write(new[] { (byte)'B',(byte)'M' });
				binaryWriter.Write(14+arrayDib.Length);
				binaryWriter.Write(0);
				binaryWriter.Write(14+40+256*4);
				binaryWriter.Write(arrayDib);
			}
			Patient patient=GetPatient(trialContext);
			MountItem mountItem=MountItems.GetOne(trialContext.Keys["slot2"]);
			(string key,string value)[] arrayFields=new[] {
				("ReceivedAt",GetTime(Taken)),("Kind","quarantine"),("Source","Example Sensor DS"),("Computer","TRIAL"),("WindowsUser","TRIAL\\xray"),("Patient",patient.GetNameLF()),
				("PatNum",ToText(patient.PatNum)),("SessionGuid",GetSession(session).ToString("D")),("Slot","Slot 2 (teeth 19)"),("Target","Slot 2 (teeth 19)"),
				("Reason","It arrived after a patient change."),("CaptureId","trial-8"),("Sequence","1"),
				("EnableId","1"),(CaptureSidecarKeys.IndexInEnable,"1"),("ImageKind","Normal"),("Redelivered","0"),("RequestedBits","8"),
				("TransferMechanism","Native"),("PixelFlavor","0"),(CaptureSidecarKeys.PixelType,"1"),(CaptureSidecarKeys.BitsPerSample,"8"),(CaptureSidecarKeys.BitDepth16InEffect,"0"),
				(CaptureSidecarKeys.MountNum,ToText(mountItem.MountNum)),(CaptureSidecarKeys.MountItemNum,ToText(mountItem.MountItemNum)),
				(CaptureSidecarKeys.SlotItemOrder,ToText(mountItem.ItemOrder)),(CaptureSidecarKeys.ToothNumbers,mountItem.ToothNumbers),
				(CaptureSidecarKeys.DocCategory,ToText(ImagesActions.CATEGORY)),(CaptureSidecarKeys.ProvNum,ToText(patient.PriProv)),("Metadata",GetMetadata("trial-8",1)+"}"),
			};
			File.WriteAllText(path+".txt","; made up for the trial\r\n"+string.Concat(arrayFields.Select(x => x.key+"="+x.value+"\r\n")),new UTF8Encoding(false));
			return MakeFileStore(trialContext).ListQuarantine().Single();
		}

		private static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		public static void SayFiled(TrialContext trialContext,CaptureFilingResult captureFilingResult) {
			trialContext.Say("Done",captureFilingResult.IsDone);
			trialContext.Say("Not done because",captureFilingResult.Error);
			foreach(string warning in captureFilingResult.ListWarnings) {
				trialContext.Say("Warning",warning);
			}
			if(captureFilingResult.Document!=null) {
				trialContext.SayKey("Image","document",captureFilingResult.Document.DocNum);
			}
			trialContext.Say("Unassigned captures left",MakeFileStore(trialContext).ListQuarantine().Count);
		}
		#endregion Unassigned captures
	}
}
