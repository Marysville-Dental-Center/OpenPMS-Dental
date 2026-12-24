// A synthetic 16-bit grey DICOM file for tests outside the capture's own (IMG-16ALL): uncompressed Explicit VR Little Endian, one frame, no patient.
// Written for C# 7.3, which some projects that may link it have.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Text;

namespace OpenPmsDentalTests {
	public static class SyntheticDicom {
		///<summary>funcSample: the 16-bit sample of a pixel. Higher is lighter (MONOCHROME2).</summary>
		public static byte[] Gray16(int width,int height,Func<int,int,ushort> funcSample) {
			byte[] arrayPixels=new byte[width*height*2];
			for(int i=0;i<width*height;i++) {
				BitConverter.GetBytes(funcSample(i%width,i/width)).CopyTo(arrayPixels,i*2);
			}
			byte[] meta=Join(Text(0x0002,0x0002,"UI","1.2.840.10008.5.1.4.1.1.7.3"),Text(0x0002,0x0003,"UI","2.25.1"),Text(0x0002,0x0010,"UI","1.2.840.10008.1.2.1"));
			return Join(new byte[128],Encoding.ASCII.GetBytes("DICM"),Element(0x0002,0x0000,"UL",BitConverter.GetBytes((uint)meta.Length)),meta,
				Text(0x0008,0x0016,"UI","1.2.840.10008.5.1.4.1.1.7.3"),US(0x0028,0x0002,1),Text(0x0028,0x0004,"CS","MONOCHROME2"),US(0x0028,0x0010,height),
				US(0x0028,0x0011,width),US(0x0028,0x0100,16),US(0x0028,0x0101,16),US(0x0028,0x0102,15),US(0x0028,0x0103,0),
				Element(0x7FE0,0x0010,"OW",arrayPixels));
		}

		private static byte[] US(ushort group,ushort element,int value) {
			return Element(group,element,"US",BitConverter.GetBytes((ushort)value));
		}

		private static byte[] Text(ushort group,ushort element,string vr,string text) {
			return Element(group,element,vr,Encoding.ASCII.GetBytes(text.Length%2==0 ? text : text+(vr=="UI" ? "\0" : " ")));
		}

		private static byte[] Element(ushort group,ushort element,string vr,byte[] value) {
			byte[] length=vr=="OW" ? Join(new byte[2],BitConverter.GetBytes((uint)value.Length)) : BitConverter.GetBytes((ushort)value.Length);
			return Join(BitConverter.GetBytes(group),BitConverter.GetBytes(element),Encoding.ASCII.GetBytes(vr),length,value);
		}

		private static byte[] Join(params byte[][] arrays) {
			using(MemoryStream memoryStream=new MemoryStream()) {
				foreach(byte[] array in arrays) {
					memoryStream.Write(array,0,array.Length);
				}
				return memoryStream.ToArray();
			}
		}
	}
}
