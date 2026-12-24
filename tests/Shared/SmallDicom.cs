// A small DICOM file for tests that need any DICOM image: 16-bit greyscale, explicit little endian, one grey. Written for C# 7.3, which one of the
// test projects has. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace OpenPmsDentalTests {
	public static class SmallDicom {
		///<summary>Every sample 0x4040 (16448 of 65535), which shows as grey 64 without a window.</summary>
		public static byte[] Create(int width,int height) {
			using(MemoryStream memoryStream=new MemoryStream())
			using(BinaryWriter binaryWriter=new BinaryWriter(memoryStream)) {
				byte[] arraySyntax=Encoding.ASCII.GetBytes("1.2.840.10008.1.2.1\0");
				binaryWriter.Write(new byte[128]);
				binaryWriter.Write(Encoding.ASCII.GetBytes("DICM"));
				Write(binaryWriter,0x0002,0x0000,"UL",BitConverter.GetBytes(8+arraySyntax.Length));
				Write(binaryWriter,0x0002,0x0010,"UI",arraySyntax);
				Write(binaryWriter,0x0028,0x0002,"US",BitConverter.GetBytes((ushort)1));
				Write(binaryWriter,0x0028,0x0004,"CS",Encoding.ASCII.GetBytes("MONOCHROME2 "));
				Write(binaryWriter,0x0028,0x0010,"US",BitConverter.GetBytes((ushort)height));
				Write(binaryWriter,0x0028,0x0011,"US",BitConverter.GetBytes((ushort)width));
				Write(binaryWriter,0x0028,0x0100,"US",BitConverter.GetBytes((ushort)16));
				Write(binaryWriter,0x0028,0x0101,"US",BitConverter.GetBytes((ushort)16));
				Write(binaryWriter,0x0028,0x0102,"US",BitConverter.GetBytes((ushort)15));
				Write(binaryWriter,0x0028,0x0103,"US",BitConverter.GetBytes((ushort)0));
				Write(binaryWriter,0x7FE0,0x0010,"OW",Enumerable.Repeat((byte)0x40,width*height*2).ToArray());
				return memoryStream.ToArray();
			}
		}

		private static void Write(BinaryWriter binaryWriter,ushort group,ushort element,string vr,byte[] arrayValue) {
			binaryWriter.Write(group);
			binaryWriter.Write(element);
			binaryWriter.Write(Encoding.ASCII.GetBytes(vr));
			if(vr=="OW") {
				binaryWriter.Write((ushort)0);
				binaryWriter.Write(arrayValue.Length);
			}
			else {
				binaryWriter.Write((ushort)arrayValue.Length);
			}
			binaryWriter.Write(arrayValue);
		}
	}
}
