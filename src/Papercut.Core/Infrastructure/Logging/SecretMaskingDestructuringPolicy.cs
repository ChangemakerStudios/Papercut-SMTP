// Papercut
//
// Copyright © 2008 - 2012 Ken Robertson
// Copyright © 2013 - 2025 Jaben Cargman
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;

using Serilog.Core;
using Serilog.Events;

namespace Papercut.Core.Infrastructure.Logging;

/// <summary>
///     Masks properties marked [PasswordPropertyText] when an object is
///     logged with the destructuring operator ({@Value}). Without it Serilog
///     writes every public property, so a password ends up in the log files
///     and the service's /api/logs buffer.
/// </summary>
public sealed class SecretMaskingDestructuringPolicy : IDestructuringPolicy
{
    public const string Mask = "***********";

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]?> _secretTypes = new();

    public bool TryDestructure(
        object value,
        ILogEventPropertyValueFactory propertyValueFactory,
        out LogEventPropertyValue result)
    {
        var properties = _secretTypes.GetOrAdd(value.GetType(), GetPropertiesIfAnyAreSecret);

        if (properties == null)
        {
            result = null!;
            return false;
        }

        var logProperties = new List<LogEventProperty>(properties.Length);

        foreach (var property in properties)
        {
            LogEventPropertyValue propertyValue;

            if (IsSecret(property))
            {
                propertyValue = new ScalarValue(Mask);
            }
            else
            {
                object? raw;
                try
                {
                    raw = property.GetValue(value);
                }
                catch (Exception ex)
                {
                    raw = $"The property accessor threw an exception: {ex.GetType().Name}";
                }

                propertyValue = propertyValueFactory.CreatePropertyValue(raw, destructureObjects: true);
            }

            logProperties.Add(new LogEventProperty(property.Name, propertyValue));
        }

        result = new StructureValue(logProperties, value.GetType().Name);
        return true;
    }

    private static PropertyInfo[]? GetPropertiesIfAnyAreSecret(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

        return properties.Any(IsSecret) ? properties : null;
    }

    private static bool IsSecret(PropertyInfo property)
    {
        // presence is what counts: a bare [PasswordPropertyText] leaves its
        // Password flag false, and the rest of Papercut masks on presence too
        return property.IsDefined(typeof(PasswordPropertyTextAttribute), inherit: true);
    }
}
