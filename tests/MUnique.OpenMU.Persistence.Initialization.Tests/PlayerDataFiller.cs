// <copyright file="PlayerDataFiller.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Collections;
using System.Reflection;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Fills all properties of an account and its objects with different values, so that tests notice each value which gets
/// lost. It finds the properties itself, so new ones are covered without a change of the tests.
/// </summary>
internal sealed class PlayerDataFiller
{
    private const int ObjectsPerCollection = 2;

    private readonly ILookup<Type, object> _configurationObjects;
    private int _lastValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerDataFiller"/> class.
    /// </summary>
    /// <param name="configuration">The configuration, to whose objects the player data refers.</param>
    public PlayerDataFiller(GameConfiguration configuration)
    {
        this._configurationObjects = DataModelDescription.GetObjects(configuration).ToLookup(obj => DataModelDescription.GetModelType(obj.GetType()));
    }

    /// <summary>
    /// Creates an account with all kinds of objects.
    /// </summary>
    /// <param name="context">The context which creates the objects.</param>
    /// <returns>The account.</returns>
    public Account CreateAccount(IContext context)
    {
        var account = context.CreateNew<Account>();
        this.Fill(account, context);
        return account;
    }

    /// <summary>
    /// Sets all values of the object and its members to new ones. Empty collections get new objects.
    /// </summary>
    /// <param name="target">The object.</param>
    /// <param name="context">The context which creates the missing members.</param>
    public void Fill(object target, IContext context)
    {
        foreach (var property in GetPersistentProperties(target))
        {
            var isMember = property.GetCustomAttribute<MemberOfAggregateAttribute>() is not null;
            if (GetItemType(property) is { } itemType)
            {
                this.FillCollection(property.GetValue(target)!, itemType, isMember, context);
            }
            else if (property.SetMethod is not { IsPublic: true } || property.PropertyType == typeof(Guid))
            {
                // It's calculated, or the identifier.
            }
            else if (!isMember)
            {
                property.SetValue(target, this.CreateValue(property));
            }
            else if (property.GetValue(target) is { } member)
            {
                this.Fill(member, context);
            }
            else
            {
                property.SetValue(target, this.CreateFilled(property.PropertyType, context));
            }
        }
    }

    /// <summary>
    /// Removes the first object of each collection of the object and its members.
    /// </summary>
    /// <param name="target">The object.</param>
    /// <param name="context">The context which tracks the objects.</param>
    /// <returns>The number of removed objects.</returns>
    public async ValueTask<int> RemoveFirstObjectsAsync(object target, IContext context)
    {
        var removed = 0;
        foreach (var property in GetPersistentProperties(target))
        {
            var isMember = property.GetCustomAttribute<MemberOfAggregateAttribute>() is not null;
            var remaining = new List<object>();
            if (GetItemType(property) is { } itemType)
            {
                var collection = property.GetValue(target)!;
                var items = ((IEnumerable)collection).Cast<object>().ToList();
                Assert.That(items, Is.Not.Empty, $"{property.DeclaringType!.Name}.{property.Name}");
                Invoke(collection, itemType, nameof(ICollection<object>.Remove), items[0]);
                removed++;
                if (isMember)
                {
                    await context.DeleteAsync(items[0]).ConfigureAwait(false);
                    remaining.AddRange(items.Skip(1));
                }
            }
            else if (isMember && property.GetValue(target) is { } member)
            {
                remaining.Add(member);
            }

            foreach (var next in remaining)
            {
                removed += await this.RemoveFirstObjectsAsync(next, context).ConfigureAwait(false);
            }
        }

        return removed;
    }

    private static IEnumerable<PropertyInfo> GetPersistentProperties(object target)
        => DataModelDescription.GetProperties(DataModelDescription.GetModelType(target.GetType()))
            .Where(property => property.GetCustomAttribute<TransientAttribute>() is null

                // The database doesn't keep the name, because the letter belongs to its receiver.
                && property is not { Name: nameof(LetterHeader.ReceiverName), DeclaringType.Name: nameof(LetterHeader) });

    private static Type? GetItemType(PropertyInfo property)
        => property.PropertyType.IsGenericType && typeof(IEnumerable).IsAssignableFrom(property.PropertyType)
            ? property.PropertyType.GetGenericArguments().Single()
            : null;

    /// <summary>
    /// Creates a unique text with only three characters, because some texts can't be longer.
    /// </summary>
    private static string CreateShortText(int number)
    {
        const string characters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        Assert.That(number, Is.LessThan(Math.Pow(characters.Length, 3)), "Too many values for unique texts.");
        return string.Create(3, number, (text, rest) =>
        {
            for (var i = text.Length - 1; i >= 0; i--)
            {
                text[i] = characters[rest % characters.Length];
                rest /= characters.Length;
            }
        });
    }

    private static void Invoke(object collection, Type itemType, string methodName, object item)
        => typeof(ICollection<>).MakeGenericType(itemType).GetMethod(methodName)!.Invoke(collection, [item]);

    private void FillCollection(object collection, Type itemType, bool isMember, IContext context)
    {
        var items = ((IEnumerable)collection).Cast<object>().ToList();
        if (isMember)
        {
            items.ForEach(item => this.Fill(item, context));
        }

        while (items.Count < ObjectsPerCollection)
        {
            var item = isMember ? this.CreateFilled(itemType, context) : this.GetConfigurationObject(itemType);
            Invoke(collection, itemType, nameof(ICollection<object>.Add), item);
            items.Add(item);
        }
    }

    private object CreateFilled(Type type, IContext context)
    {
        var instance = context.CreateNew(type);
        this.Fill(instance, context);
        return instance;
    }

    private object CreateValue(PropertyInfo property)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var number = ++this._lastValue;
        if (type.IsEnum)
        {
            // Not the first one if possible, because that's the default value.
            var values = Enum.GetValues(type);
            return values.GetValue(values.Length == 1 ? 0 : 1 + (number % (values.Length - 1)))!;
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.String => CreateShortText(number),
            TypeCode.Boolean => true,
            TypeCode.Byte => (byte)(1 + (number % byte.MaxValue)),
            TypeCode.Int16 => (short)number,
            TypeCode.Int32 => number,
            TypeCode.Int64 => int.MaxValue + (long)number,
            TypeCode.Single => number + 0.25f,
            TypeCode.Double => number + 0.125,
            TypeCode.DateTime => new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddMinutes(number),
            _ when type == typeof(byte[]) => BitConverter.GetBytes(number),
            _ => this.GetConfigurationObject(type),
        };
    }

    private object GetConfigurationObject(Type type)
    {
        var objects = this._configurationObjects[type].ToList();
        Assert.That(objects, Is.Not.Empty, $"The configuration has no {type.Name}.");
        return objects[++this._lastValue % objects.Count];
    }
}
