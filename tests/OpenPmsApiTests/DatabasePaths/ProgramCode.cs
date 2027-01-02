// ONE-PATH (docs/specs/one-path-plan.md): the compiled program as DatabasePathTests reads it: its types and methods with the instructions of each. Nothing of it is run.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace OpenPmsApi.Tests.DatabasePaths {
	internal sealed class CodeType {
		///<summary>With its namespace; a type inside another after a slash.</summary>
		public string Name="";
		public string Base="";
		public readonly List<string> ListInterfaces=new List<string>();
		public readonly List<CodeMethod> ListMethods=new List<CodeMethod>();
		///<summary>Those that inherit from it, or have it as an interface.</summary>
		public readonly List<CodeType> ListDerived=new List<CodeType>();
		///<summary>Of the fields that belong to an object.</summary>
		public readonly List<string> ListFieldTypes=new List<string>();
		public CodeAssembly Assembly=null!;
		public CodeType? Outer;
		///<summary>Of a window, a control or a class beside them.</summary>
		public bool IsUi;
		///<summary>Something that is reached makes an object of it.</summary>
		public bool IsMade;
	}

	internal enum CodeCallKind {
		Call,
		CallVirtual,
		New,
		///<summary>A delegate to the method: whoever gets it may call it.</summary>
		Delegate,
		TypeOf,
	}

	internal sealed class CodeCall {
		public CodeCallKind Kind;
		///<summary>Null outside the program.</summary>
		public CodeMethod? Method;
		///<summary>For New and TypeOf, a type of the program.</summary>
		public CodeType? TypeMade;
		public string Name="";
		public string TypeName="";
		public int CountParameters;
	}

	internal sealed class CodeMethod {
		public CodeType Type=null!;
		public string Name="";
		public int CountParameters;
		public int CountLocals;
		public bool IsVirtual;
		public bool IsAbstract;
		public bool IsVoid;
		public bool IsBool;
		///<summary>Null without a body.</summary>
		public byte[]? Il;
		public ExceptionRegion[] ArrayRegions=Array.Empty<ExceptionRegion>();
		///<summary>What it calls in the parts that can run. Set by KnownValues.</summary>
		public List<CodeCall> ListCalls=new List<CodeCall>();
		///<summary>What it answers. Null while it is not known that it answers at all.</summary>
		public KnownValue? Answer;
		public bool IsReached;
		public string FullName => Type.Name+"."+Name;

		///<summary>Class.Method as in the source: a lambda or an async method is in a class or a method that the compiler made.</summary>
		public string GetShortName() {
			string name=Name;
			CodeType type=Type;
			while(type.Outer!=null) {
				string inner=type.Name.Substring(type.Outer.Name.Length+1);
				if(!inner.StartsWith("<",StringComparison.Ordinal)) {
					break;
				}
				if(!inner.StartsWith("<>",StringComparison.Ordinal)) {
					name=inner;
				}
				type=type.Outer;
			}
			int end=name.IndexOf('>');
			if(name.StartsWith("<",StringComparison.Ordinal) && end>1) {
				name=name.Substring(1,end-1);
			}
			return type.Name.Substring(type.Name.LastIndexOf('.')+1)+"."+name;
		}
	}

	///<summary>What a call names.</summary>
	internal struct MethodName {
		public string Key;
		public string TypeName;
		public string Name;
		public int CountParameters;
		public bool IsVoid;
		public bool IsInstance;
	}

	internal sealed class CodeAssembly {
		private static readonly NameProvider _nameProvider=new NameProvider();
		private readonly PEReader _peReader;
		private readonly MetadataReader _metadataReader;

		public CodeAssembly(string path) {
			_peReader=new PEReader(new MemoryStream(File.ReadAllBytes(path)));
			_metadataReader=_peReader.GetMetadataReader();
		}

		public List<CodeType> ReadTypes(bool isUi,Dictionary<string,string> dictFieldTypes) {
			Dictionary<TypeDefinitionHandle,CodeType> dictTypes=new Dictionary<TypeDefinitionHandle,CodeType>();
			foreach(TypeDefinitionHandle handle in _metadataReader.TypeDefinitions) {//the outer type stands before those inside it
				TypeDefinition typeDefinition=_metadataReader.GetTypeDefinition(handle);
				CodeType type=new CodeType { Name=GetName(_metadataReader,handle),Base=GetTypeName(typeDefinition.BaseType),Assembly=this,IsUi=isUi };
				type.ListInterfaces.AddRange(typeDefinition.GetInterfaceImplementations().Select(x => GetTypeName(_metadataReader.GetInterfaceImplementation(x).Interface)));
				if(!typeDefinition.GetDeclaringType().IsNil) {
					type.Outer=dictTypes[typeDefinition.GetDeclaringType()];
				}
				foreach(FieldDefinition fieldDefinition in typeDefinition.GetFields().Select(x => _metadataReader.GetFieldDefinition(x))) {
					string typeOfField=fieldDefinition.DecodeSignature(_nameProvider,null);
					dictFieldTypes[type.Name+"::"+_metadataReader.GetString(fieldDefinition.Name)]=typeOfField;
					if((fieldDefinition.Attributes&FieldAttributes.Static)==0) {
						type.ListFieldTypes.Add(StripArguments(typeOfField));
					}
				}
				foreach(MethodDefinition methodDefinition in typeDefinition.GetMethods().Select(x => _metadataReader.GetMethodDefinition(x))) {
					type.ListMethods.Add(ReadMethod(type,methodDefinition));
				}
				dictTypes[handle]=type;
			}
			return dictTypes.Values.ToList();
		}

		private CodeMethod ReadMethod(CodeType type,MethodDefinition methodDefinition) {
			MethodSignature<string> signature=methodDefinition.DecodeSignature(_nameProvider,null);
			CodeMethod method=new CodeMethod {
				Type=type,Name=_metadataReader.GetString(methodDefinition.Name),CountParameters=signature.ParameterTypes.Length,
				IsVirtual=(methodDefinition.Attributes&MethodAttributes.Virtual)!=0,IsAbstract=(methodDefinition.Attributes&MethodAttributes.Abstract)!=0,
				IsVoid=signature.ReturnType=="Void",IsBool=signature.ReturnType=="Boolean",
			};
			if(methodDefinition.RelativeVirtualAddress!=0 && (methodDefinition.ImplAttributes&MethodImplAttributes.CodeTypeMask)==MethodImplAttributes.IL) {
				MethodBodyBlock methodBodyBlock=_peReader.GetMethodBody(methodDefinition.RelativeVirtualAddress);
				method.Il=methodBodyBlock.GetILBytes();
				method.ArrayRegions=methodBodyBlock.ExceptionRegions.ToArray();
				method.CountLocals=methodBodyBlock.LocalSignature.IsNil ? 0
					: _metadataReader.GetStandaloneSignature(methodBodyBlock.LocalSignature).DecodeLocalSignature(_nameProvider,null).Length;
			}
			Keys[method]=GetKey(type.Name,method.Name,signature);
			return method;
		}

		public readonly Dictionary<CodeMethod,string> Keys=new Dictionary<CodeMethod,string>();

		public MethodName GetMethodName(int token) {
			return GetMethodName(MetadataTokens.EntityHandle(token));
		}

		///<summary>The types that a call gives its method or its class: Patient of Get&lt;Patient&gt;() and of Adapter&lt;Patient&gt;.Get(). "!0" and "!!0" stand for the caller's own.</summary>
		public IReadOnlyList<string> GetTypeArguments(int token) {
			EntityHandle handle=MetadataTokens.EntityHandle(token);
			List<string> listTypes=new List<string>();
			if(handle.Kind==HandleKind.MethodSpecification) {
				MethodSpecification methodSpecification=_metadataReader.GetMethodSpecification((MethodSpecificationHandle)handle);
				listTypes.AddRange(methodSpecification.DecodeSignature(_nameProvider,null));
				handle=methodSpecification.Method;
			}
			if(handle.Kind==HandleKind.MemberReference) {
				EntityHandle parent=_metadataReader.GetMemberReference((MemberReferenceHandle)handle).Parent;
				if(parent.Kind==HandleKind.TypeSpecification) {
					string name=_metadataReader.GetTypeSpecification((TypeSpecificationHandle)parent).DecodeSignature(_nameProvider,null);
					string stripped=StripArguments(name);
					if(stripped.Length<name.Length) {
						listTypes.AddRange(name.Substring(stripped.Length+1,name.Length-stripped.Length-2).Split(','));
					}
				}
			}
			return listTypes;
		}

		///<summary>The text of an ldstr.</summary>
		public string GetText(int token) {
			return _metadataReader.GetUserString((UserStringHandle)MetadataTokens.Handle(token));
		}

		private MethodName GetMethodName(EntityHandle handle) {
			switch(handle.Kind) {
				case HandleKind.MethodSpecification:
					return GetMethodName(_metadataReader.GetMethodSpecification((MethodSpecificationHandle)handle).Method);
				case HandleKind.MethodDefinition:
					MethodDefinition methodDefinition=_metadataReader.GetMethodDefinition((MethodDefinitionHandle)handle);
					return Make(GetName(_metadataReader,methodDefinition.GetDeclaringType()),methodDefinition.Name,methodDefinition.DecodeSignature(_nameProvider,null));
				default:
					MemberReference memberReference=_metadataReader.GetMemberReference((MemberReferenceHandle)handle);
					return Make(GetTypeName(memberReference.Parent),memberReference.Name,memberReference.DecodeMethodSignature(_nameProvider,null));
			}
		}

		private MethodName Make(string typeName,StringHandle stringHandle,MethodSignature<string> signature) {
			string name=_metadataReader.GetString(stringHandle);
			return new MethodName { Key=GetKey(typeName,name,signature),TypeName=typeName,Name=name,CountParameters=signature.ParameterTypes.Length,IsVoid=signature.ReturnType=="Void",
				IsInstance=signature.Header.IsInstance };
		}

		private static string GetKey(string typeName,string name,MethodSignature<string> signature) {
			return typeName+"::"+name+"("+string.Join(",",signature.ParameterTypes)+")"+signature.GenericParameterCount;
		}

		///<summary>Of an indirect call: how much it takes from the stack, and whether it leaves something there.</summary>
		public (int countTaken,bool isVoid) GetIndirect(int token) {
			MethodSignature<string> signature=_metadataReader.GetStandaloneSignature((StandaloneSignatureHandle)MetadataTokens.EntityHandle(token)).DecodeMethodSignature(_nameProvider,null);
			return (signature.ParameterTypes.Length+1,signature.ReturnType=="Void");
		}

		public string GetFieldName(int token) {
			EntityHandle handle=MetadataTokens.EntityHandle(token);
			if(handle.Kind==HandleKind.FieldDefinition) {
				FieldDefinition fieldDefinition=_metadataReader.GetFieldDefinition((FieldDefinitionHandle)handle);
				return GetName(_metadataReader,fieldDefinition.GetDeclaringType())+"::"+_metadataReader.GetString(fieldDefinition.Name);
			}
			MemberReference memberReference=_metadataReader.GetMemberReference((MemberReferenceHandle)handle);
			return GetTypeName(memberReference.Parent)+"::"+_metadataReader.GetString(memberReference.Name);
		}

		///<summary>"" when the token names no type.</summary>
		public string GetTypeName(int token) {
			return GetTypeName(MetadataTokens.EntityHandle(token));
		}

		private string GetTypeName(EntityHandle handle) {
			if(handle.IsNil) {
				return "";
			}
			switch(handle.Kind) {
				case HandleKind.TypeDefinition:
					return GetName(_metadataReader,(TypeDefinitionHandle)handle);
				case HandleKind.TypeReference:
					return GetName(_metadataReader,(TypeReferenceHandle)handle);
				case HandleKind.TypeSpecification:
					return StripArguments(_metadataReader.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(_nameProvider,null));
				default:
					return "";
			}
		}

		private static string GetName(MetadataReader metadataReader,TypeDefinitionHandle handle) {
			TypeDefinition typeDefinition=metadataReader.GetTypeDefinition(handle);
			string name=metadataReader.GetString(typeDefinition.Name);
			if(!typeDefinition.GetDeclaringType().IsNil) {
				return GetName(metadataReader,typeDefinition.GetDeclaringType())+"/"+name;
			}
			string space=metadataReader.GetString(typeDefinition.Namespace);
			return space=="" ? name : space+"."+name;
		}

		private static string GetName(MetadataReader metadataReader,TypeReferenceHandle handle) {
			TypeReference typeReference=metadataReader.GetTypeReference(handle);
			string name=metadataReader.GetString(typeReference.Name);
			if(typeReference.ResolutionScope.Kind==HandleKind.TypeReference) {
				return GetName(metadataReader,(TypeReferenceHandle)typeReference.ResolutionScope)+"/"+name;
			}
			string space=metadataReader.GetString(typeReference.Namespace);
			return space=="" ? name : space+"."+name;
		}

		///<summary>List`1 of List`1&lt;Patient&gt;.</summary>
		private static string StripArguments(string name) {
			if(!name.EndsWith(">",StringComparison.Ordinal)) {
				return name;
			}
			int depth=0;
			for(int i=name.Length-1;i>=0;i--) {
				depth+=name[i]=='>' ? 1 : name[i]=='<' ? -1 : 0;
				if(depth==0) {
					return name.Substring(0,i);
				}
			}
			return name;
		}

		///<summary>Types by their names.</summary>
		private sealed class NameProvider:ISignatureTypeProvider<string,object?> {
			public string GetArrayType(string elementType,ArrayShape shape) => elementType+"[,]";
			public string GetByReferenceType(string elementType) => elementType+"&";
			public string GetFunctionPointerType(MethodSignature<string> signature) => "function";
			public string GetGenericInstantiation(string genericType,ImmutableArray<string> typeArguments) => genericType+"<"+string.Join(",",typeArguments)+">";
			public string GetGenericMethodParameter(object? genericContext,int index) => "!!"+index;
			public string GetGenericTypeParameter(object? genericContext,int index) => "!"+index;
			public string GetModifiedType(string modifier,string unmodifiedType,bool isRequired) => unmodifiedType;
			public string GetPinnedType(string elementType) => elementType;
			public string GetPointerType(string elementType) => elementType+"*";
			public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
			public string GetSZArrayType(string elementType) => elementType+"[]";
			public string GetTypeFromDefinition(MetadataReader reader,TypeDefinitionHandle handle,byte rawTypeKind) => GetName(reader,handle);
			public string GetTypeFromReference(MetadataReader reader,TypeReferenceHandle handle,byte rawTypeKind) => GetName(reader,handle);
			public string GetTypeFromSpecification(MetadataReader reader,object? genericContext,TypeSpecificationHandle handle,byte rawTypeKind)
				=> reader.GetTypeSpecification(handle).DecodeSignature(this,genericContext);
		}
	}

	///<summary>The assemblies of the program together.</summary>
	internal sealed class ProgramCode {
		public readonly Dictionary<string,CodeType> DictTypes=new Dictionary<string,CodeType>(StringComparer.Ordinal);
		public readonly List<CodeMethod> ListMethods=new List<CodeMethod>();
		///<summary>Class::field, and the name of its type.</summary>
		public readonly Dictionary<string,string> DictFieldTypes=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly Dictionary<string,CodeMethod> _dictMethods=new Dictionary<string,CodeMethod>(StringComparer.Ordinal);

		public static ProgramCode Read(string folder,IEnumerable<string> enumerableUi,IEnumerable<string> enumerableOther) {
			ProgramCode programCode=new ProgramCode();
			HashSet<string> hashSetUi=enumerableUi.ToHashSet(StringComparer.Ordinal);
			foreach(string name in hashSetUi.Concat(enumerableOther)) {
				CodeAssembly assembly=new CodeAssembly(Path.Combine(folder,name+".dll"));
				foreach(CodeType type in assembly.ReadTypes(hashSetUi.Contains(name),programCode.DictFieldTypes)) {
					programCode.DictTypes.TryAdd(type.Name,type);
					foreach(CodeMethod method in type.ListMethods) {
						programCode.ListMethods.Add(method);
						programCode._dictMethods.TryAdd(assembly.Keys[method],method);
					}
				}
			}
			foreach(CodeType type in programCode.DictTypes.Values) {
				foreach(CodeType above in type.ListInterfaces.Append(type.Base).Select(programCode.FindType).OfType<CodeType>()) {
					above.ListDerived.Add(type);
				}
			}
			return programCode;
		}

		public CodeType? FindType(string name) {
			return DictTypes.GetValueOrDefault(name);
		}

		///<summary>The type and those that it inherits from, as far as they are the program's.</summary>
		public IEnumerable<CodeType> GetWithBases(CodeType? type) {
			for(;type!=null;type=FindType(type.Base)) {
				yield return type;
			}
		}

		public IEnumerable<string> GetInterfaces(CodeType type) {
			return GetWithBases(type).SelectMany(x => x.ListInterfaces).SelectMany(x => (FindType(x)?.ListInterfaces??new List<string>()).Append(x));
		}

		///<summary>Null for a method outside the program.</summary>
		public CodeMethod? FindMethod(MethodName methodName) {
			if(_dictMethods.TryGetValue(methodName.Key,out CodeMethod? method)) {
				return method;
			}
			string tail=methodName.Key.Substring(methodName.Key.IndexOf("::",StringComparison.Ordinal));
			foreach(CodeType type in GetWithBases(FindType(methodName.TypeName))) {
				if(_dictMethods.TryGetValue(type.Name+tail,out method)) {
					return method;
				}
				if(type.Name.Contains('`')) {//a call names it with the arguments of the type that inherits
					method=type.ListMethods.FirstOrDefault(x => x.Name==methodName.Name && x.CountParameters==methodName.CountParameters);
					if(method!=null) {
						return method;
					}
				}
			}
			return null;
		}
	}

	///<summary>The instructions one after the other.</summary>
	internal static class Instructions {
		private static readonly OpCode[] _arrayOneByte=new OpCode[256];
		private static readonly OpCode[] _arrayTwoBytes=new OpCode[256];

		static Instructions() {
			foreach(OpCode opCode in typeof(OpCodes).GetFields().Select(x => (OpCode)x.GetValue(null)!)) {
				(opCode.Size==1 ? _arrayOneByte : _arrayTwoBytes)[(ushort)opCode.Value&0xFF]=opCode;
			}
		}

		///<summary>position: of the instruction; then of what comes with it.</summary>
		public static OpCode Read(byte[] il,ref int position) {
			byte first=il[position++];
			return first==0xFE ? _arrayTwoBytes[il[position++]] : _arrayOneByte[first];
		}

		///<summary>How long that is, what comes with the instruction.</summary>
		public static int GetSize(OpCode opCode,byte[] il,int position) {
			switch(opCode.OperandType) {
				case OperandType.InlineNone:
					return 0;
				case OperandType.ShortInlineBrTarget:
				case OperandType.ShortInlineI:
				case OperandType.ShortInlineVar:
					return 1;
				case OperandType.InlineVar:
					return 2;
				case OperandType.InlineI8:
				case OperandType.InlineR:
					return 8;
				case OperandType.InlineSwitch:
					return 4+4*BitConverter.ToInt32(il,position);
				default:
					return 4;
			}
		}

		///<summary>Where the instruction can go on besides the next one. position: of what comes with it.</summary>
		public static IEnumerable<int> GetTargets(OpCode opCode,byte[] il,int position) {
			int next=position+GetSize(opCode,il,position);
			switch(opCode.OperandType) {
				case OperandType.ShortInlineBrTarget:
					yield return next+(sbyte)il[position];
					break;
				case OperandType.InlineBrTarget:
					yield return next+BitConverter.ToInt32(il,position);
					break;
				case OperandType.InlineSwitch:
					int count=BitConverter.ToInt32(il,position);
					for(int i=0;i<count;i++) {
						yield return next+BitConverter.ToInt32(il,position+4+4*i);
					}
					break;
			}
		}

		public static int CountTaken(StackBehaviour stackBehaviour) {
			string name=stackBehaviour.ToString();
			return name=="Pop0" || name=="Varpop" ? 0 : name.Split('_').Length;
		}

		public static int CountPut(StackBehaviour stackBehaviour) {
			return stackBehaviour==StackBehaviour.Push0 || stackBehaviour==StackBehaviour.Varpush ? 0 : stackBehaviour==StackBehaviour.Push1_push1 ? 2 : 1;
		}
	}
}
