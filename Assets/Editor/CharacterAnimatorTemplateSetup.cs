using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ARProject.Editor
{
    [InitializeOnLoad]
    public static class CharacterAnimatorTemplateSetup
    {
        private readonly struct Template
        {
            public readonly string ControllerPath;
            public readonly bool UsesQCombo;

            public Template(string controllerPath, bool usesQCombo = false)
            {
                ControllerPath = controllerPath;
                UsesQCombo = usesQCombo;
            }
        }

        private static readonly Template[] Templates =
        {
            new Template("Assets/Models/Vi/vi.controller"),
            new Template("Assets/Models/Renekton/renekton.controller"),
            new Template("Assets/Models/Azir/azir.controller"),
            new Template("Assets/Models/Master Yi/master_yi.controller"),
            new Template("Assets/Models/Jayce/jayce.controller"),
            new Template("Assets/Models/Kennen/kennen.controller"),
            new Template("Assets/Models/Jarvan/jarvan_iv.controller"),
            new Template("Assets/Models/Yasuo/yasuo.controller", true)
        };

        static CharacterAnimatorTemplateSetup()
        {
            EditorApplication.delayCall += ConfigureAll;
        }

        [InitializeOnLoadMethod]
        private static void ScheduleConfiguration()
        {
            EditorApplication.delayCall -= ConfigureAll;
            EditorApplication.delayCall += ConfigureAll;
        }

        [MenuItem("AR Project/Configure All Character Animator Templates")]
        private static void ConfigureAll()
        {
            bool changedAny = false;

            foreach (Template template in Templates)
            {
                AnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<AnimatorController>(template.ControllerPath);
                if (controller == null || controller.layers.Length == 0)
                {
                    Debug.LogWarning($"Could not configure Animator Controller at {template.ControllerPath}");
                    continue;
                }

                if (ConfigureController(controller, template.UsesQCombo))
                {
                    EditorUtility.SetDirty(controller);
                    changedAny = true;
                }
            }

            if (!changedAny)
                return;

            AssetDatabase.SaveAssets();
            Debug.Log("✓ Configured character Q/W/E/R and Run Animator templates");
        }

        private static bool ConfigureController(AnimatorController controller, bool usesQCombo)
        {
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState idle = stateMachine.defaultState;
            if (idle == null)
            {
                Debug.LogWarning($"{controller.name} has no default Idle state.");
                return false;
            }

            bool changed = false;
            List<string> abilityNames = usesQCombo
                ? new List<string> { "Q1", "Q2", "Q3", "W", "E", "R" }
                : new List<string> { "Q", "W", "E", "R" };

            for (int index = 0; index < abilityNames.Count; index++)
            {
                string abilityName = abilityNames[index];
                changed |= EnsureParameter(controller, abilityName, AnimatorControllerParameterType.Trigger);

                AnimatorState abilityState = EnsureState(
                    stateMachine,
                    abilityName,
                    new Vector3(450f, index * 70f),
                    ref changed);

                changed |= EnsureAnyStateTransition(stateMachine, abilityState, abilityName);
                changed |= EnsureReturnTransition(abilityState, idle);
            }

            changed |= EnsureParameter(controller, "IsRunning", AnimatorControllerParameterType.Bool);
            AnimatorState run = EnsureState(stateMachine, "Run", new Vector3(200f, 160f), ref changed);
            changed |= EnsureBoolTransition(idle, run, "IsRunning", true);
            changed |= EnsureBoolTransition(run, idle, "IsRunning", false);

            return changed;
        }

        private static AnimatorState EnsureState(
            AnimatorStateMachine stateMachine,
            string stateName,
            Vector3 position,
            ref bool changed)
        {
            AnimatorState state = stateMachine.states
                .Select(child => child.state)
                .FirstOrDefault(candidate => candidate.name == stateName);

            if (state != null)
                return state;

            changed = true;
            return stateMachine.AddState(stateName, position);
        }

        private static bool EnsureParameter(
            AnimatorController controller,
            string parameterName,
            AnimatorControllerParameterType parameterType)
        {
            if (controller.parameters.Any(parameter => parameter.name == parameterName))
                return false;

            controller.AddParameter(parameterName, parameterType);
            return true;
        }

        private static bool EnsureAnyStateTransition(
            AnimatorStateMachine stateMachine,
            AnimatorState destination,
            string triggerName)
        {
            if (stateMachine.anyStateTransitions.Any(transition =>
                    transition.destinationState == destination &&
                    transition.conditions.Any(condition => condition.parameter == triggerName)))
                return false;

            AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(destination);
            transition.hasExitTime = false;
            transition.duration = 0.05f;
            transition.canTransitionToSelf = true;
            transition.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
            return true;
        }

        private static bool EnsureReturnTransition(AnimatorState state, AnimatorState idle)
        {
            if (state.transitions.Any(transition => transition.destinationState == idle))
                return false;

            AnimatorStateTransition transition = state.AddTransition(idle);
            transition.hasExitTime = true;
            transition.exitTime = 0.95f;
            transition.duration = 0.05f;
            return true;
        }

        private static bool EnsureBoolTransition(
            AnimatorState source,
            AnimatorState destination,
            string parameterName,
            bool expectedValue)
        {
            if (source.transitions.Any(transition =>
                    transition.destinationState == destination &&
                    transition.conditions.Any(condition =>
                        condition.parameter == parameterName &&
                        condition.mode == (expectedValue ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot))))
                return false;

            AnimatorStateTransition newTransition = source.AddTransition(destination);
            newTransition.hasExitTime = false;
            newTransition.duration = 0.1f;
            newTransition.AddCondition(
                expectedValue ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                0f,
                parameterName);
            return true;
        }
    }
}
