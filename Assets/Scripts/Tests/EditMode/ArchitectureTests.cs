using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game.Simulation.Core;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;

namespace Game.Tests
{
    /// <summary>S1-01 and S1-04: the simulation assembly stays free of scene types (anti-pattern A1).</summary>
    public class ArchitectureTests
    {
        private static readonly string[] Forbidden =
        {
            "UnityEngine.MonoBehaviour", "UnityEngine.GameObject", "UnityEngine.Transform", "UnityEngine.Time",
            "UnityEngine.Random", "UnityEngine.Debug", "UnityEngine.Resources", "UnityEngine.Component", "UnityEngine.Behaviour",
        };

        [NoAutoStaticsCleanup]
        private static readonly Assembly Simulation = typeof(TowerSim).Assembly;

        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static Type[] SimulationTypes()
        {
            try { return Simulation.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return Array.FindAll(e.Types, t => t != null); }
        }

        [Test]
        public void SimulationAssemblyReferencesOnlyCoreModule()
        {
            foreach (AssemblyName reference in Simulation.GetReferencedAssemblies())
            {
                string name = reference.Name;
                // Unity.Scripting: Unity's compiler adds RequiredByAssemblyAttribute and
                // StubBodyIfTypeNotInstantiatedAttribute from it; our source uses neither.
                bool allowed = name == "UnityEngine.CoreModule" || name == "UnityEngine" || name == "mscorlib" || name == "netstandard" ||
                               name == "Unity.Scripting" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal);
                Assert.IsTrue(allowed, "Game.Simulation references " + name + ".");
            }
        }

        [Test]
        public void NoSimulationTypeDerivesFromOrReferencesSceneTypes()
        {
            var problems = new List<string>();
            foreach (Type type in SimulationTypes())
            {
                for (Type b = type.BaseType; b != null; b = b.BaseType) Check(b, type.FullName + " derives from", problems);
                foreach (FieldInfo f in type.GetFields(All)) Check(f.FieldType, type.FullName + "." + f.Name, problems);
                foreach (MethodBase m in Methods(type))
                {
                    string where = type.FullName + "." + m.Name;
                    foreach (ParameterInfo p in m.GetParameters()) Check(p.ParameterType, where, problems);
                    var info = m as MethodInfo;
                    if (info != null) Check(info.ReturnType, where, problems);
                    ScanBody(m, where, problems);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void NoSimulationSystemTakesAScriptableObject()
        {
            Type scriptable = Simulation.GetType("Game.Simulation.Blueprints.RoomBlueprint").BaseType;
            Assert.AreEqual("UnityEngine.ScriptableObject", scriptable.FullName);
            foreach (Type type in SimulationTypes())
            {
                // Only the blueprint asset classes and the baker may touch ScriptableObject.
                if (type.Namespace == "Game.Simulation.Blueprints") continue;
                foreach (FieldInfo f in type.GetFields(All))
                    Assert.IsFalse(scriptable.IsAssignableFrom(f.FieldType), type.FullName + "." + f.Name + " holds a ScriptableObject.");
                foreach (MethodBase m in Methods(type))
                    foreach (ParameterInfo p in m.GetParameters())
                        Assert.IsFalse(scriptable.IsAssignableFrom(p.ParameterType), type.FullName + "." + m.Name + " takes a ScriptableObject.");
            }
        }

        [Test]
        public void TheScannerCatchesAForbiddenReference()
        {
            // Guards the guard: a method that touches a forbidden type must be reported.
            var problems = new List<string>();
            ScanBody(typeof(ArchitectureTests).GetMethod("TouchesForbiddenType", All), "probe", problems);
            Assert.IsNotEmpty(problems);
        }

        private static float TouchesForbiddenType()
        {
            return UnityEngine.Time.deltaTime;
        }

        private static IEnumerable<MethodBase> Methods(Type type)
        {
            foreach (MethodInfo m in type.GetMethods(All)) yield return m;
            foreach (ConstructorInfo c in type.GetConstructors(All)) yield return c;
        }

        private static void Check(Type type, string where, List<string> problems)
        {
            if (type == null) return;
            if (type.HasElementType) { Check(type.GetElementType(), where, problems); return; }
            if (type.IsGenericType)
                foreach (Type argument in type.GetGenericArguments()) Check(argument, where, problems);
            string name = type.IsGenericType ? type.GetGenericTypeDefinition().FullName : type.FullName;
            if (name != null && Array.IndexOf(Forbidden, name) >= 0) problems.Add(where + " -> " + name);
        }

        [NoAutoStaticsCleanup]
        private static Dictionary<short, OpCode> _opCodes;

        private static Dictionary<short, OpCode> OpCodeTable()
        {
            if (_opCodes != null) return _opCodes;
            _opCodes = new Dictionary<short, OpCode>();
            foreach (FieldInfo f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var op = (OpCode)f.GetValue(null);
                _opCodes[op.Value] = op;
            }
            return _opCodes;
        }

        /// <summary>Walks a method's IL and checks every type, method and field it refers to.</summary>
        private static void ScanBody(MethodBase method, string where, List<string> problems)
        {
            MethodBody body;
            try { body = method.GetMethodBody(); } catch (Exception) { return; }
            if (body == null) return;
            byte[] il = body.GetILAsByteArray();
            if (il == null) return;
            foreach (LocalVariableInfo local in body.LocalVariables) Check(local.LocalType, where, problems);
            Dictionary<short, OpCode> table = OpCodeTable();
            Module module = method.Module;
            Type[] typeArgs = method.DeclaringType != null && method.DeclaringType.IsGenericType ? method.DeclaringType.GetGenericArguments() : null;
            Type[] methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
            int i = 0;
            while (i < il.Length)
            {
                short value = il[i++];
                if (value == 0xFE && i < il.Length) value = (short)(0xFE00 | il[i++]);
                OpCode op;
                if (!table.TryGetValue(value, out op)) return;
                switch (op.OperandType)
                {
                    case OperandType.InlineNone: break;
                    case OperandType.ShortInlineBrTarget:
                    case OperandType.ShortInlineI:
                    case OperandType.ShortInlineVar: i += 1; break;
                    case OperandType.InlineVar: i += 2; break;
                    case OperandType.InlineI8:
                    case OperandType.InlineR: i += 8; break;
                    case OperandType.InlineSwitch:
                        int count = BitConverter.ToInt32(il, i);
                        i += 4 + count * 4;
                        break;
                    case OperandType.InlineMethod:
                    case OperandType.InlineField:
                    case OperandType.InlineType:
                    case OperandType.InlineTok:
                        int token = BitConverter.ToInt32(il, i);
                        i += 4;
                        try
                        {
                            MemberInfo member = module.ResolveMember(token, typeArgs, methodArgs);
                            var asType = member as Type;
                            Check(asType ?? member.DeclaringType, where, problems);
                        }
                        catch (Exception) { }
                        break;
                    default: i += 4; break;
                }
            }
        }
    }
}
