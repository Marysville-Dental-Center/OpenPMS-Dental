// SCRIBE-1b (docs/specs/scribe-1-dictation.md, sections 3 and 7): the microphones Windows offers now, each with the key it is known by on every
// computer and the sample rate it gives itself. No microphone is opened for the list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>Asks Windows each time; a window calls it off its UI thread.</summary>
	public sealed class Microphones:IDictationMicrophones {
		///<summary>Where Windows' device tree keeps an audio endpoint, before its ID.</summary>
		private const string InstanceIdPrefix=@"SWD\MMDEVAPI\";
		private readonly IDictationDeviceTree _dictationDeviceTree;

		public Microphones():this(new DictationDeviceTree()) {
		}

		public Microphones(IDictationDeviceTree dictationDeviceTree) {
			_dictationDeviceTree=dictationDeviceTree;
		}

		///<summary>Those connected and turned on, in Windows' order; empty when there is none or Windows' audio service is not running.</summary>
		public List<DictationMicrophone> GetMicrophones() {
			List<DictationMicrophone> listMicrophones=new List<DictationMicrophone>();
			try {
				using MMDeviceEnumerator mmDeviceEnumerator=new MMDeviceEnumerator();
				string deviceIdDefault="";
				if(mmDeviceEnumerator.TryGetDefaultAudioEndpoint(DataFlow.Capture,Role.Console,out MMDevice? mmDeviceDefault)) {
					using(mmDeviceDefault) {
						deviceIdDefault=mmDeviceDefault.ID;
					}
				}
				using MMDeviceCollection mmDeviceCollection=mmDeviceEnumerator.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active);
				int count=mmDeviceCollection.Count;
				for(int i=0;i<count;i++) {
					try {
						using MMDevice mmDevice=mmDeviceCollection[i];
						listMicrophones.Add(GetMicrophone(mmDevice,deviceIdDefault));
					}
					//Unplugged while it was read, or a property in a form NAudio does not read: the others still count.
					catch(Exception ex) when(ex is COMException || ex is NotImplementedException || ex is NotSupportedException) {
						ApiLog.Write("Dictation: a microphone could not be read: 0x"+ex.HResult.ToString("X8"));
					}
				}
			}
			catch(COMException ex) {
				ApiLog.Write("Dictation: the microphones could not be listed: 0x"+ex.HResult.ToString("X8"));
			}
			return listMicrophones;
		}

		private DictationMicrophone GetMicrophone(MMDevice mmDevice,string deviceIdDefault) {
			string deviceId=mmDevice.ID;
			string name="";
			if(mmDevice.Properties.TryGetValue(PropertyKeys.PKEY_Device_FriendlyName,out object? objectName)) {
				name=objectName as string ?? "";
			}
			List<DictationDeviceNode> listNodes=_dictationDeviceTree.GetNodes(InstanceIdPrefix+deviceId);
			DictationDeviceKey dictationDeviceKey=DictationDeviceKey.Get(listNodes,name) ?? DictationDeviceKey.Get(listNodes,"Microphone")!;
			return new DictationMicrophone {
				DeviceId=deviceId,
				DeviceKey=dictationDeviceKey.Key,
				IsKeyUnique=dictationDeviceKey.IsKeyUnique,
				Name=dictationDeviceKey.Name,
				SampleRate=mmDevice.Properties.TryGetValue(PropertyKeys.PKEY_AudioEngine_DeviceFormat,out object? objectFormat)
					? GetSampleRate(objectFormat as byte[]) : 0,
				IsDefault=deviceId==deviceIdDefault,
			};
		}

		///<summary>The sample rate in the bytes of a WAVEFORMATEX, 0 when they are not one or it is no microphone's.</summary>
		public static int GetSampleRate(byte[]? bytesFormat) {
			if(bytesFormat==null || bytesFormat.Length<16) {
				return 0;
			}
			uint sampleRate=BinaryPrimitives.ReadUInt32LittleEndian(bytesFormat.AsSpan(4));
			return sampleRate>=DictationCaptureFormat.SampleRateMin && sampleRate<=DictationCaptureFormat.SampleRateMax ? (int)sampleRate : 0;
		}
	}
}
