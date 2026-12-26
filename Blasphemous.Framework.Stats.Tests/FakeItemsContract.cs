using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;

namespace Blasphemous.Framework.Stats.Tests
{
    public enum FakeItemsContractFault
    {
        None,
        MissingEffectBase,
        MissingEquipTrigger,
        MissingHost,
        PublicHost,
        AbstractHost,
        HostWithWrongBase,
        HostWithoutPublicConstructor,
        MissingSetEffect,
        PrivateSetEffect,
        SetEffectWithWrongReturnType,
        SetEffectWithWrongParameter,
        MissingAbilityName,
        PublicAbilityName,
        WritableAbilityName,
        AbilityNameWithWrongReturnType,
        ConcreteAbilityName,
        MissingAbilityEffectTime,
        AbilityEffectTimeWithWrongReturnType,
        MissingPrayerEffectTime,
        PrayerEffectTimeWithWrongReturnType,
        MissingUsePrayerDurationModifier,
        UsePrayerDurationModifierWithWrongReturnType,
        MissingActivateOnce,
        ActivateOnceWithWrongReturnType,
    }

    /// <summary>
    /// Emits reflection-only contract fixtures. These are metadata impostors, never an Items runtime.
    /// </summary>
    internal static class FakeItemsContract
    {
        private const string ItemsNamespace = "Blasphemous.Framework.Items";
        private const TypeAttributes PublicAbstract =
            TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Class | TypeAttributes.BeforeFieldInit;

        internal static Assembly Emit(FakeItemsContractFault fault = FakeItemsContractFault.None)
        {
            AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(
                new AssemblyName("ItemFramework")
                {
                    Version = new Version(0, 2, 0, 0),
                    CultureInfo = CultureInfo.InvariantCulture,
                },
                AssemblyBuilderAccess.Run);
            ModuleBuilder module = assembly.DefineDynamicModule("ItemFramework.dll");

            if (fault == FakeItemsContractFault.MissingEffectBase)
            {
                return assembly;
            }

            Type effect = module.DefineType(ItemsNamespace + ".ModItemEffect", PublicAbstract).CreateType();
            TypeBuilder equip = DefineTrigger(module, "ModItemEffectOnEquip", effect);
            TypeBuilder ability = DefineTrigger(module, "ModItemEffectOnAbility", effect);
            TypeBuilder prayerUse = DefineTrigger(module, "ModItemEffectOnPrayerUse", effect);
            TypeBuilder acquire = DefineTrigger(module, "ModItemEffectOnAcquire", effect);

            if (fault != FakeItemsContractFault.MissingEquipTrigger)
            {
                equip.CreateType();
            }

            AddMetadata(ability, "AbilityName", typeof(string), typeof(int),
                fault == FakeItemsContractFault.MissingAbilityName,
                fault == FakeItemsContractFault.PublicAbilityName,
                fault == FakeItemsContractFault.WritableAbilityName,
                fault == FakeItemsContractFault.AbilityNameWithWrongReturnType,
                fault == FakeItemsContractFault.ConcreteAbilityName);
            AddMetadata(ability, "EffectTime", typeof(float), typeof(int),
                fault == FakeItemsContractFault.MissingAbilityEffectTime,
                false,
                false,
                fault == FakeItemsContractFault.AbilityEffectTimeWithWrongReturnType,
                false);
            AddMetadata(prayerUse, "EffectTime", typeof(float), typeof(int),
                fault == FakeItemsContractFault.MissingPrayerEffectTime,
                false,
                false,
                fault == FakeItemsContractFault.PrayerEffectTimeWithWrongReturnType,
                false);
            AddMetadata(prayerUse, "UsePrayerDurationModifier", typeof(bool), typeof(int),
                fault == FakeItemsContractFault.MissingUsePrayerDurationModifier,
                false,
                false,
                fault == FakeItemsContractFault.UsePrayerDurationModifierWithWrongReturnType,
                false);
            AddMetadata(acquire, "ActivateOnce", typeof(bool), typeof(int),
                fault == FakeItemsContractFault.MissingActivateOnce,
                false,
                false,
                fault == FakeItemsContractFault.ActivateOnceWithWrongReturnType,
                false);

            ability.CreateType();
            prayerUse.CreateType();
            acquire.CreateType();

            if (fault == FakeItemsContractFault.MissingHost
                || fault == FakeItemsContractFault.MissingEquipTrigger)
            {
                return assembly;
            }

            DefineHost(module, effect, fault).CreateType();
            return assembly;
        }

        internal static Assembly EmitWithIdentity(string name, string version, string culture)
        {
            var identity = new AssemblyName(name)
            {
                Version = new Version(version),
                CultureInfo = string.IsNullOrEmpty(culture)
                    ? CultureInfo.InvariantCulture
                    : new CultureInfo(culture),
            };
            AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(identity, AssemblyBuilderAccess.Run);
            assembly.DefineDynamicModule(name + ".dll");
            return assembly;
        }

        /// <summary>
        /// Writes a real loadable DLL under the expected simple name with the wrong assembly version.
        /// It is used only as an incompatible file in a disposable AppDomain's private application base.
        /// </summary>
        internal static void SaveIncompatibleIdentityOnDisk(string path)
        {
            AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(
                new AssemblyName("ItemFramework")
                {
                    Version = new Version(0, 1, 0, 0),
                    CultureInfo = CultureInfo.InvariantCulture,
                },
                AssemblyBuilderAccess.RunAndSave,
                Path.GetDirectoryName(path));
            ModuleBuilder module = assembly.DefineDynamicModule("ItemFramework.dll", Path.GetFileName(path));
            module.DefineType("Incompatible.ItemsProbe", TypeAttributes.Public | TypeAttributes.Class).CreateType();
            assembly.Save(Path.GetFileName(path));
        }

        private static TypeBuilder DefineTrigger(ModuleBuilder module, string name, Type effect)
        {
            return module.DefineType(ItemsNamespace + "." + name, PublicAbstract, effect);
        }

        private static void AddMetadata(
            TypeBuilder trigger,
            string propertyName,
            Type returnType,
            Type wrongReturnType,
            bool missing,
            bool isPublic,
            bool writable,
            bool wrongReturn,
            bool concrete)
        {
            if (missing)
            {
                return;
            }

            Type signature = wrongReturn ? wrongReturnType : returnType;
            string getterName = "get_" + propertyName;
            PropertyBuilder property = trigger.DefineProperty(propertyName, PropertyAttributes.None, signature, null);
            MethodAttributes visibility = isPublic ? MethodAttributes.Public : MethodAttributes.Family;
            MethodAttributes getterAttributes = visibility
                | MethodAttributes.Virtual
                | MethodAttributes.HideBySig
                | MethodAttributes.SpecialName;
            if (!concrete)
            {
                getterAttributes |= MethodAttributes.Abstract;
            }

            MethodBuilder getter = trigger.DefineMethod(getterName, getterAttributes, signature, Type.EmptyTypes);
            if (concrete)
            {
                ILGenerator il = getter.GetILGenerator();
                if (signature == typeof(string))
                {
                    il.Emit(OpCodes.Ldnull);
                }
                else if (signature == typeof(float))
                {
                    il.Emit(OpCodes.Ldc_R4, 0f);
                }
                else
                {
                    il.Emit(OpCodes.Ldc_I4_0);
                }

                il.Emit(OpCodes.Ret);
            }

            property.SetGetMethod(getter);
            if (writable)
            {
                MethodBuilder setter = trigger.DefineMethod(
                    "set_" + propertyName,
                    visibility | MethodAttributes.Virtual | MethodAttributes.Abstract | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                    typeof(void),
                    new[] { signature });
                property.SetSetMethod(setter);
            }
        }

        private static TypeBuilder DefineHost(ModuleBuilder module, Type effect, FakeItemsContractFault fault)
        {
            TypeAttributes attributes = TypeAttributes.Class | TypeAttributes.BeforeFieldInit;
            attributes |= fault == FakeItemsContractFault.PublicHost ? TypeAttributes.Public : TypeAttributes.NotPublic;
            if (fault == FakeItemsContractFault.AbstractHost)
            {
                attributes |= TypeAttributes.Abstract;
            }

            Type parent = fault == FakeItemsContractFault.HostWithWrongBase
                ? typeof(object)
                : typeof(global::Framework.Inventory.ObjectEffect);
            TypeBuilder host = module.DefineType(ItemsNamespace + ".ModItemEffectSystem", attributes, parent);

            MethodAttributes constructorAttributes = MethodAttributes.HideBySig
                | MethodAttributes.SpecialName
                | MethodAttributes.RTSpecialName;
            constructorAttributes |= fault == FakeItemsContractFault.HostWithoutPublicConstructor
                ? MethodAttributes.Private
                : MethodAttributes.Public;
            ConstructorBuilder constructor = host.DefineConstructor(
                constructorAttributes,
                CallingConventions.Standard,
                Type.EmptyTypes);
            ILGenerator constructorIl = constructor.GetILGenerator();
            constructorIl.Emit(OpCodes.Ldarg_0);
            ConstructorInfo baseConstructor = parent.GetConstructor(Type.EmptyTypes)
                ?? throw new InvalidOperationException("The fake host base has no parameterless constructor.");
            constructorIl.Emit(OpCodes.Call, baseConstructor);
            constructorIl.Emit(OpCodes.Ret);

            switch (fault)
            {
                case FakeItemsContractFault.MissingSetEffect:
                    DefineMethod(host, "AttachEffect", MethodAttributes.Public, typeof(void), new[] { effect });
                    break;
                case FakeItemsContractFault.PrivateSetEffect:
                    DefineMethod(host, "SetEffect", MethodAttributes.Private, typeof(void), new[] { effect });
                    break;
                case FakeItemsContractFault.SetEffectWithWrongReturnType:
                    DefineMethod(host, "SetEffect", MethodAttributes.Public, typeof(int), new[] { effect });
                    break;
                case FakeItemsContractFault.SetEffectWithWrongParameter:
                    DefineMethod(host, "SetEffect", MethodAttributes.Public, typeof(void), new[] { typeof(string) });
                    break;
                default:
                    DefineMethod(host, "SetEffect", MethodAttributes.Public, typeof(void), new[] { effect });
                    break;
            }

            return host;
        }

        private static void DefineMethod(
            TypeBuilder type,
            string name,
            MethodAttributes visibility,
            Type returnType,
            Type[] parameters)
        {
            MethodBuilder method = type.DefineMethod(
                name,
                visibility | MethodAttributes.HideBySig,
                returnType,
                parameters);
            ILGenerator il = method.GetILGenerator();
            if (returnType == typeof(int))
            {
                il.Emit(OpCodes.Ldc_I4_0);
            }

            il.Emit(OpCodes.Ret);
        }
    }
}
