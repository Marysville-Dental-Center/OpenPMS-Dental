// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 7): the devices of this computer as Windows' Plug and Play keeps them (cfgmgr32), read only: a
// device by its instance ID, and what it hangs on. A device is not opened for this.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OpenPmsDental {
	///<summary>Where device keys read a device from; the tests give their own.</summary>
	public interface IDictationDeviceTree {
		///<summary>The device and what it hangs on, upwards; empty when Windows does not know it.</summary>
		List<DictationDeviceNode> GetNodes(string instanceId);
		///<summary>The name a Bluetooth device was paired under, "" when it is not paired here. address: 12 lower-case hexadecimal digits.</summary>
		string GetBluetoothName(string address);
	}

	public sealed class DictationDeviceTree:IDictationDeviceTree {
		///<summary>An audio endpoint or a keyboard is at most four or five steps below its device; the limit also ends a tree that is not one.</summary>
		private const int NodesMax=10;
		private const int IdLengthMax=200;//MAX_DEVICE_ID_LEN
		private const uint CR_SUCCESS=0;
		private const uint CM_GETIDLIST_FILTER_ENUMERATOR=1;
		private const uint DEVPROP_TYPE_STRING=0x12;
		private static readonly Guid _guidDevice=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
		private static readonly Guid _guidReported=new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2");
		private static readonly Guid _guidBluetooth=new Guid("2bd67d8b-8beb-48d5-87e0-6cda3428040a");

		public List<DictationDeviceNode> GetNodes(string instanceId) {
			List<DictationDeviceNode> listNodes=new List<DictationDeviceNode>();
			if(instanceId=="" || instanceId.Length>=IdLengthMax || CM_Locate_DevNodeW(out uint devInst,instanceId,0)!=CR_SUCCESS) {
				return listNodes;
			}
			while(listNodes.Count<NodesMax) {
				char[] id=new char[IdLengthMax+1];
				if(CM_Get_Device_IDW(devInst,id,(uint)id.Length,0)!=CR_SUCCESS) {
					break;
				}
				listNodes.Add(new DictationDeviceNode {
					InstanceId=GetText(id),
					FriendlyName=GetProperty(devInst,_guidDevice,14),//DEVPKEY_Device_FriendlyName
					ReportedName=GetProperty(devInst,_guidReported,4),//DEVPKEY_Device_BusReportedDeviceDesc
					BluetoothAddress=GetProperty(devInst,_guidBluetooth,1),//DEVPKEY_Bluetooth_DeviceAddress
				});
				if(CM_Get_Parent(out uint devInstParent,devInst,0)!=CR_SUCCESS) {
					break;
				}
				devInst=devInstParent;
			}
			return listNodes;
		}

		///<summary>The paired device stands beside its services in the tree, not above them, so it is looked up by its own ID: older Bluetooth, then low
		///energy.</summary>
		public string GetBluetoothName(string address) {
			foreach(string enumerator in new string[] { @"BTHENUM\DEV_",@"BTHLE\DEV_" }) {
				char[] ids=new char[4*IdLengthMax];//one address is paired once: one ID, and the end of the list
				if(CM_Get_Device_ID_ListW(enumerator+address.ToUpperInvariant(),ids,(uint)ids.Length,CM_GETIDLIST_FILTER_ENUMERATOR)!=CR_SUCCESS) {
					continue;
				}
				string instanceId=GetText(ids);
				if(instanceId!="" && CM_Locate_DevNodeW(out uint devInst,instanceId,0)==CR_SUCCESS) {
					string name=GetProperty(devInst,_guidDevice,14);
					if(name!="") {
						return name;
					}
				}
			}
			return "";
		}

		private static string GetProperty(uint devInst,Guid guid,uint pid) {
			DevPropKey devPropKey=new DevPropKey { FmtId=guid,Pid=pid };
			char[] text=new char[1024];//a longer text is no name: Windows then gives none
			uint size=(uint)text.Length*sizeof(char);
			if(CM_Get_DevNode_PropertyW(devInst,ref devPropKey,out uint type,text,ref size,0)!=CR_SUCCESS || type!=DEVPROP_TYPE_STRING) {
				return "";
			}
			return GetText(text);
		}

		private static string GetText(char[] text) {
			int index=Array.IndexOf(text,'\0');
			return new string(text,0,index<0 ? text.Length : index);
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct DevPropKey {
			public Guid FmtId;
			public uint Pid;
		}

		[DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
		private static extern uint CM_Locate_DevNodeW(out uint devInst,string deviceId,uint flags);

		[DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
		private static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] buffer,uint length,uint flags);

		[DllImport("cfgmgr32.dll",ExactSpelling=true)]
		private static extern uint CM_Get_Parent(out uint devInstParent,uint devInst,uint flags);

		[DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
		private static extern uint CM_Get_Device_IDW(uint devInst,[Out] char[] buffer,uint length,uint flags);

		[DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
		private static extern uint CM_Get_DevNode_PropertyW(uint devInst,ref DevPropKey propertyKey,out uint propertyType,[Out] char[] buffer,
			ref uint bufferSize,uint flags);
	}
}
