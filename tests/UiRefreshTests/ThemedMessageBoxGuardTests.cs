// THEMED-MSGBOX (docs/specs/themed-message-box.md, sections 4 and 6.1): every message box of the program and its exes is the program's themed
// box. The guard reads the built assemblies' IL: no method calls Windows Forms' or WPF's MessageBox.Show (a call, a method group, a delegate)
// except UiMessageBox's fallback in CodeBase (not interactive, the window could not be made). A call that names Windows' box, or a file in a
// namespace without the class that hides it, fails here with the method that calls it. The hiding classes exist where section 4 puts them.
// The exes and libraries without CodeBase (UpdateFileCopier, RdlDesign, RdlViewer, RdlEngine) and the developer tools keep Windows' box
// (section 5) and are not read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ThemedMessageBoxGuardTests {
		///<summary>The program's assemblies and the shipped exes that reference CodeBase, each by its project folder (bin\Debug).</summary>
		private static readonly (string Folder,string Name)[] _arrayAssemblies=new[] {
			("CodeBase","CodeBase"),("OpenPmsDentalBusiness","OpenPmsDentalBusiness"),("OpenPmsDental","OpenPmsDental"),("WpfControlsOD","WpfControlsOD"),
			("OpenPmsDentalGraph","OpenPmsDentalGraph"),("ODR","ODR"),("ImagingCapture","ImagingCapture"),("ImagingDeviceManager","ImagingDeviceManager"),
			("SparksToothChart","SparksToothChart"),("CentralManager","CentralManager"),("ServiceManager","ServiceManager"),
			("OpenPmsDentalDbSettings","OpenPmsDentalDbSettings"),("OpenPmsDentalUpdater","OpenPmsDentalUpdater"),("OpenPmsDentalHL7","OpenPmsDentalHL7"),
			("OpenPmsDentalServer","OpenPmsDentalServer") };
		///<summary>The only type that may call Windows' box: the themed box's fallback (its lambdas' closure types are nested in it).</summary>
		private const string TYPE_ALLOWED="CodeBase.UiMessageBox";

		[TestMethod]
		public void NoMethodCallsWindowsMessageBox_ButTheThemedBoxsFallback() {
			List<string> listCalls=new List<string>();
			int countAllowed=0;
			foreach((string folder,string name) in _arrayAssemblies) {
				string path=Path.Combine(RepoPaths.Root(),folder,"bin","Debug",name+".dll");
				Assert.IsTrue(File.Exists(path),"Build "+folder+" first: "+path);
				foreach(string call in GetCallsToWindowsMessageBox(path)) {
					if(name=="CodeBase" && (call.StartsWith(TYPE_ALLOWED+"::",StringComparison.Ordinal) || call.StartsWith(TYPE_ALLOWED+"/",StringComparison.Ordinal))) {
						countAllowed++;
						continue;
					}
					listCalls.Add(name+": "+call);
				}
			}
			Assert.IsTrue(countAllowed>=2,"UiMessageBox's fallbacks to Windows Forms' and WPF's box are found (the reader works): "+countAllowed);
			Assert.AreEqual(0,listCalls.Count,"Windows' MessageBox is called directly; call MessageBox.Show in a namespace whose MessageBox hides "
				+"Windows' (ODMessageBox, docs/specs/themed-message-box.md section 4) or UiMessageBox.Show:"+Environment.NewLine
				+string.Join(Environment.NewLine,listCalls));
		}

		[TestMethod]
		public void TheReader_FindsADirectCall() {
			//This test assembly calls Windows' box in ClaimDeliveryGallery (the before pictures): the reader finds it there.
			List<string> listCalls=GetCallsToWindowsMessageBox(typeof(ThemedMessageBoxGuardTests).Assembly.Location);
			Assert.IsTrue(listCalls.Any(x => x.StartsWith("UiRefreshTests.ClaimDeliveryGallery",StringComparison.Ordinal)),string.Join("; ",listCalls));
		}

		[TestMethod]
		public void HidingClasses_InEveryNamespaceThatShowsABox() {
			string root=RepoPaths.Root();
			(string Path,string Namespace,string Modifier)[] arrayClasses=new[] {
				(@"WpfControlsOD\UI\Dialogs\MessageBox.cs","OpenPmsDental","public"),(@"WpfControlsOD\UI\Dialogs\MessageBox.cs","WpfControls","internal"),
				(@"CodeBase\Controls\MessageBox.cs","CodeBase","internal"),(@"OpenPmsDentalBusiness\MessageBox.cs","OpenPmsDentalBusiness","internal"),
				(@"OpenPmsDentalGraph\MessageBox.cs","OpenPmsDentalGraph","internal"),(@"ODR\MessageBox.cs","ODR","internal"),
				(@"CentralManager\MessageBox.cs","CentralManager","internal"),(@"ServiceManager\MessageBox.cs","ServiceManager","internal"),
				(@"OpenPmsDentalDbSettings\MessageBox.cs","OpenPmsDentalDbSettings","internal"),(@"OpenPmsDentalUpdater\MessageBox.cs","OpenPmsDentalUpdater","internal") };
			foreach((string path,string ns,string modifier) in arrayClasses) {
				string text=File.ReadAllText(Path.Combine(root,path));
				int indexNamespace=text.IndexOf("namespace "+ns+" {",StringComparison.Ordinal);
				Assert.IsTrue(indexNamespace>=0,path+" has namespace "+ns);
				int indexClass=text.IndexOf(modifier+" class MessageBox : ODMessageBox",indexNamespace,StringComparison.Ordinal);
				Assert.IsTrue(indexClass>indexNamespace,path+": "+modifier+" class MessageBox : ODMessageBox in "+ns);
			}
			Assert.IsFalse(File.Exists(Path.Combine(root,@"OpenPmsDental\UI\MessageBox.cs")),"OpenPmsDental.MessageBox moved to WpfControlsOD");
		}

		///<summary>Every call, method group or delegate (call, callvirt, ldftn, ldvirtftn, newobj) to System.Windows.Forms.MessageBox.Show or
		///System.Windows.MessageBox.Show in the assembly's IL, as "Type::Method".</summary>
		public static List<string> GetCallsToWindowsMessageBox(string path) {
			List<string> listCalls=new List<string>();
			using FileStream fileStream=File.OpenRead(path);
			using PEReader peReader=new PEReader(fileStream);
			MetadataReader metadataReader=peReader.GetMetadataReader();
			HashSet<EntityHandle> hashSetShow=new HashSet<EntityHandle>();
			foreach(MemberReferenceHandle memberReferenceHandle in metadataReader.MemberReferences) {
				MemberReference memberReference=metadataReader.GetMemberReference(memberReferenceHandle);
				if(metadataReader.GetString(memberReference.Name)!="Show" || memberReference.Parent.Kind!=HandleKind.TypeReference) {
					continue;
				}
				TypeReference typeReference=metadataReader.GetTypeReference((TypeReferenceHandle)memberReference.Parent);
				string nameType=metadataReader.GetString(typeReference.Namespace)+"."+metadataReader.GetString(typeReference.Name);
				if(nameType=="System.Windows.Forms.MessageBox" || nameType=="System.Windows.MessageBox") {
					hashSetShow.Add(memberReferenceHandle);
				}
			}
			if(hashSetShow.Count==0) {
				return listCalls;
			}
			foreach(TypeDefinitionHandle typeDefinitionHandle in metadataReader.TypeDefinitions) {
				TypeDefinition typeDefinition=metadataReader.GetTypeDefinition(typeDefinitionHandle);
				string nameType=GetTypeName(metadataReader,typeDefinition);
				foreach(MethodDefinitionHandle methodDefinitionHandle in typeDefinition.GetMethods()) {
					MethodDefinition methodDefinition=metadataReader.GetMethodDefinition(methodDefinitionHandle);
					if(methodDefinition.RelativeVirtualAddress==0) {
						continue;
					}
					MethodBodyBlock methodBodyBlock=peReader.GetMethodBody(methodDefinition.RelativeVirtualAddress);
					foreach(int token in GetMethodTokens(methodBodyBlock.GetILBytes())) {
						EntityHandle entityHandle=MetadataTokens.EntityHandle(token);
						if(hashSetShow.Contains(entityHandle)) {
							listCalls.Add(nameType+"::"+metadataReader.GetString(methodDefinition.Name));
						}
					}
				}
			}
			return listCalls;
		}

		///<summary>The type's full name, nested types as Outer/Inner.</summary>
		private static string GetTypeName(MetadataReader metadataReader,TypeDefinition typeDefinition) {
			string name=metadataReader.GetString(typeDefinition.Name);
			TypeDefinitionHandle typeDefinitionHandleOuter=typeDefinition.GetDeclaringType();
			if(!typeDefinitionHandleOuter.IsNil) {
				return GetTypeName(metadataReader,metadataReader.GetTypeDefinition(typeDefinitionHandleOuter))+"/"+name;
			}
			string ns=metadataReader.GetString(typeDefinition.Namespace);
			return ns=="" ? name : ns+"."+name;
		}

		private static readonly Dictionary<short,OpCode> _dictOpCodes=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static)
			.Select(x => (OpCode)x.GetValue(null)!).ToDictionary(x => x.Value);

		///<summary>The method tokens of the IL's InlineMethod operands (call, callvirt, newobj, ldftn, ldvirtftn, jmp).</summary>
		private static IEnumerable<int> GetMethodTokens(byte[] arrayIL) {
			int i=0;
			while(i<arrayIL.Length) {
				short value=arrayIL[i];
				i++;
				if(value==0xFE) {
					value=unchecked((short)(0xFE00|arrayIL[i]));
					i++;
				}
				if(!_dictOpCodes.TryGetValue(value,out OpCode opCode)) {
					throw new InvalidDataException("Unknown IL opcode 0x"+value.ToString("X"));
				}
				switch(opCode.OperandType) {
					case OperandType.InlineNone:
						break;
					case OperandType.ShortInlineBrTarget:
					case OperandType.ShortInlineI:
					case OperandType.ShortInlineVar:
						i+=1;
						break;
					case OperandType.InlineVar:
						i+=2;
						break;
					case OperandType.InlineI8:
					case OperandType.InlineR:
						i+=8;
						break;
					case OperandType.InlineSwitch:
						int count=BitConverter.ToInt32(arrayIL,i);
						i+=4+4*count;
						break;
					case OperandType.InlineMethod:
						yield return BitConverter.ToInt32(arrayIL,i);
						i+=4;
						break;
					default:
						i+=4;
						break;
				}
			}
		}
	}
}
