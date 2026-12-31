// READS-SETUP (docs/port-notes/READS-L1.md, "Who reads a left-out column today"): a column that a list in memory from the OpenPMS API is without stops whoever reads it, so every class of the program that reads
// one is named in left-out-readers.tsv, with how it gets the value. Found in the compiled program: each call of such a property. For preferences the same is done by LeftOutPreferenceTests. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LeftOutReadersTests {
		///<summary>The lines that are still open or unchecked. It only gets smaller: lower it with each that is done.</summary>
		private const int COUNT_TO_DO=2;
		private const BindingFlags ALL=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
		private static readonly string[] _arrayStates=new[] { "own","database","open","unchecked" };

		///<summary>The getters of the columns that no list of their class has.</summary>
		private static Dictionary<MethodBase,string> GetLeftOut() {
			Dictionary<MethodBase,string> dictGetters=new Dictionary<MethodBase,string>();
			foreach(IGrouping<Type,ApiReferenceList> group in ApiReferenceLists.All.GroupBy(x => x.Table.TypeRow)) {
				HashSet<string> hashSetListed=group.SelectMany(x => x.Table.Fields).Select(x => x.Column.Name).ToHashSet(StringComparer.Ordinal);
				foreach(FieldInfo fieldInfo in group.Key.GetFields(ALL).Where(x => x.GetCustomAttribute<B.ColumnFieldAttribute>()!=null)) {
					string name=fieldInfo.GetCustomAttribute<B.ColumnFieldAttribute>()!.Name;
					if(!hashSetListed.Contains(name)) {
						dictGetters[group.Key.GetProperty(name)!.GetGetMethod(nonPublic:true)!]=group.Key.Name+"."+name;
					}
				}
			}
			return dictGetters;
		}

		///<summary>The numbers by which the module's code calls the methods: those of its own table of methods, or of the table of references to other modules.</summary>
		private static Dictionary<int,string> GetTokens(Module module,Dictionary<MethodBase,string> dictGetters) {
			Dictionary<int,string> dictTokens=dictGetters.Where(x => x.Key.Module==module).ToDictionary(x => x.Key.MetadataToken,x => x.Value);
			for(int row=1;;row++) {
				MemberInfo? memberInfo;
				try {
					memberInfo=module.ResolveMember(0x0A000000|row);
				}
				catch(ArgumentOutOfRangeException) {
					return dictTokens;
				}
				catch(Exception ex) when(ex is ArgumentException || ex is BadImageFormatException || ex is IOException || ex is TypeLoadException || ex is MissingMemberException) {
					continue;//of a generic type, or of a library that is not here: none of ours
				}
				if(memberInfo is MethodBase methodBase && dictGetters.TryGetValue(methodBase,out string? column)) {
					dictTokens[0x0A000000|row]=column;
				}
			}
		}

		///<summary>The instructions by their number; those of two bytes begin with 0xFE.</summary>
		private static readonly Dictionary<int,OpCode> _dictOpCodes=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static).Select(x => x.GetValue(null)).OfType<OpCode>()
			.ToDictionary(x => x.Value&0xFFFF);

		///<summary>The numbers of the methods that the code calls. One instruction after the other: the bytes of a number or a jump can look like a call.</summary>
		private static IEnumerable<int> GetCalled(byte[] arrayIL) {
			int i=0;
			while(i<arrayIL.Length) {
				OpCode opCode=_dictOpCodes[arrayIL[i]==0xFE ? 0xFE00|arrayIL[i+1] : arrayIL[i]];
				i+=opCode.Size;
				if(opCode==OpCodes.Call || opCode==OpCodes.Callvirt) {
					yield return BitConverter.ToInt32(arrayIL,i);
				}
				i+=opCode.OperandType switch {
					OperandType.InlineNone => 0,
					OperandType.ShortInlineBrTarget => 1,
					OperandType.ShortInlineI => 1,
					OperandType.ShortInlineVar => 1,
					OperandType.InlineVar => 2,
					OperandType.InlineI8 => 8,
					OperandType.InlineR => 8,
					OperandType.InlineSwitch => 4+4*BitConverter.ToInt32(arrayIL,i),
					_ => 4
				};
			}
		}

		private static IEnumerable<Type> GetTypes(Assembly assembly) {
			try {
				return assembly.GetTypes();
			}
			catch(ReflectionTypeLoadException ex) {
				return ex.Types.Where(x => x!=null)!;
			}
		}

		///<summary>"Column	class" of every reader. A lambda and a nested class count for the class around them; the generated reader and writer of the table's rows (Crud) is none.</summary>
		private static SortedSet<string> FindReaders() {
			Dictionary<MethodBase,string> dictGetters=GetLeftOut();
			SortedSet<string> sortedSetReaders=new SortedSet<string>(StringComparer.Ordinal);
			foreach(Assembly assembly in new[] { typeof(B.Patient),typeof(OpenPmsDental.FormPractice),typeof(OpenPmsDental.SetupListsL) }.Select(x => x.Assembly).Distinct()) {
				Dictionary<int,string> dictTokens=GetTokens(assembly.ManifestModule,dictGetters);
				foreach(Type type in GetTypes(assembly).Where(x => x.Namespace!="OpenPmsDentalBusiness.Crud")) {
					Type typeOutermost=type;
					while(typeOutermost.DeclaringType!=null) {
						typeOutermost=typeOutermost.DeclaringType;
					}
					foreach(MethodBase methodBase in type.GetMethods(ALL).Cast<MethodBase>().Concat(type.GetConstructors(ALL))) {
						byte[]? arrayIL=methodBase.GetMethodBody()?.GetILAsByteArray();
						foreach(int token in arrayIL==null ? Enumerable.Empty<int>() : GetCalled(arrayIL)) {
							if(dictTokens.TryGetValue(token,out string? column)) {
								sortedSetReaders.Add(column+"\t"+typeOutermost.Name);
							}
						}
					}
				}
			}
			return sortedSetReaders;
		}

		private static List<string[]> ReadNamed() {
			return File.ReadAllLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests","left-out-readers.tsv")).Where(x => x!="" && !x.StartsWith("#",StringComparison.Ordinal)).Select(x => x.Split('\t')).ToList();
		}

		[TestMethod]
		public void EveryReader_IsNamed_AndNoOther() {
			List<string[]> listNamed=ReadNamed();
			Assert.IsTrue(listNamed.All(x => x.Length==4 && _arrayStates.Contains(x[2]) && (x[2]=="unchecked" || x[3]!="")),"Column, class, how and a word about it.");
			SortedSet<string> sortedSetFound=FindReaders();
			Assert.IsTrue(sortedSetFound.Contains("Employee.PayrollID\tFormEmployeeEdit"),"The search finds what is there.");
			List<string> listReaders=listNamed.ConvertAll(x => x[0]+"\t"+x[1]);
			Assert.AreEqual(listReaders.Count,listReaders.Distinct().Count());
			Assert.AreEqual("",string.Join("\r\n",sortedSetFound.Except(listReaders)),"The list in memory from the OpenPMS API is without these columns, so this code stops there. Get the value by a read of its own (or do without "
				+"it: ApiLeftOut.IsNotKnown), and name the class in left-out-readers.tsv.");
			Assert.AreEqual("",string.Join("\r\n",listReaders.Except(sortedSetFound)),"Nothing reads these any more: take them out of left-out-readers.tsv.");
		}

		[TestMethod]
		public void WhatIsOpen_OnlyGetsLess() {
			Assert.AreEqual(COUNT_TO_DO,ReadNamed().Count(x => x[2]=="open" || x[2]=="unchecked"),"A new reader gets its value by a read of its own. When one was done, lower COUNT_TO_DO.");
		}
	}
}
