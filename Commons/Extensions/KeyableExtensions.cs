using System.Collections.Generic;
using System.Linq;
using SportDJ.Commons.Models.Interfaces;
using SportDJ.Commons.Models.Records;

namespace SportDJ.Commons.Extensions;

public static class KeyableExtensions
{
    #region Public Methods

    /// <summary>
    /// Returns the stored key of the controller, or none. In contrast to LoadKey it only reads.
    /// </summary>
    public static Key FindKey(this List<ControllerKey>? keys, string? controllerId)
    {
        var result = default(Key);

        if (!string.IsNullOrWhiteSpace(controllerId)
            && keys != default)
        {
            result = keys
                .FirstOrDefault(k => k.Controller == controllerId)?.Key ?? default;
        }

        return result;
    }

    /// <summary>
    /// Sets the key to the stored assignment of the controller, or to none. A key from the time before the keys
    /// were stored per controller is taken over by the first controller which asks for it.
    /// Returns true if the stored assignments changed, so the settings have to be saved.
    /// </summary>
    public static bool LoadKey(this IKeyable keyable, string? controllerId)
    {
        var result = false;
        var key = default(Key);

        if (!string.IsNullOrWhiteSpace(controllerId)
            && keyable.Keys != default)
        {
            var assignment = keyable.Keys
                .FirstOrDefault(k => k.Controller == controllerId);

            if (assignment == default)
            {
                assignment = keyable.Keys
                    .FirstOrDefault(k => string.IsNullOrWhiteSpace(k.Controller));

                if (assignment != default)
                {
                    assignment.Controller = controllerId;

                    result = true;
                }
            }

            key = assignment?.Key ?? default;
        }

        keyable.Key = key;

        return result;
    }

    /// <summary>
    /// Sets the key and stores it as the assignment of the controller. No key removes the assignment.
    /// </summary>
    public static void StoreKey(this IKeyable keyable, string? controllerId, Key key)
    {
        keyable.Key = key;

        keyable.Keys.StoreKey(
            controllerId: controllerId,
            key: key);
    }

    /// <summary>
    /// Stores the key as the assignment of the controller. No key removes the assignment.
    /// </summary>
    public static void StoreKey(this List<ControllerKey>? keys, string? controllerId, Key key)
    {
        if (!string.IsNullOrWhiteSpace(controllerId)
            && keys != default)
        {
            keys.RemoveAll(k => k.Controller == controllerId);

            if (key != default)
            {
                keys.Add(new ControllerKey
                {
                    Controller = controllerId,
                    Key = key,
                });
            }
        }
    }

    #endregion Public Methods
}
