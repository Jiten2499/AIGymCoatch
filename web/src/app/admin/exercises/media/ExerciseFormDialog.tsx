"use client";

import { useState, type FormEvent } from "react";
import { FormActions, FormDialog, FormField } from "../../../../components/FormDialog";
import { ApiError } from "../../../../lib/api";
import {
  createExercise,
  difficulties,
  exerciseTypes,
  muscleGroups,
  updateExercise,
  type CreateExerciseInput,
  type ExerciseDetail,
} from "../../../../lib/exerciseMedia";

export function ExerciseFormDialog({
  exercise,
  onCancel,
  onSaved,
}: {
  exercise?: ExerciseDetail | null;
  onCancel: () => void;
  onSaved: (exercise: ExerciseDetail) => void;
}) {
  const editing = Boolean(exercise);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [form, setForm] = useState<CreateExerciseInput>({
    name: exercise?.name ?? "",
    description: exercise?.description ?? "",
    instructions: exercise?.instructions ?? "",
    muscleGroup: exercise?.muscleGroup ?? "Chest",
    equipment: exercise?.equipment ?? "",
    exerciseType: exercise?.exerciseType ?? "Strength",
    difficulty: exercise?.difficulty ?? "Beginner",
  });

  async function submit(event: FormEvent) {
    event.preventDefault();
    setPending(true);
    setError(null);
    const payload = {
      ...form,
      description: form.description?.trim() || null,
      instructions: form.instructions?.trim() || null,
      equipment: form.equipment?.trim() || null,
    };
    try {
      const saved = editing && exercise
        ? await updateExercise(exercise.id, payload)
        : await createExercise(payload);
      onSaved(saved);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : editing ? "Could not update the exercise." : "Could not create the exercise.");
    } finally {
      setPending(false);
    }
  }

  return (
    <FormDialog onCancel={onCancel} title={editing ? "Edit Exercise" : "Add Exercise"}>
      <form className="grid gap-4" onSubmit={submit}>
        <FormField label="Name">
          <input className="field" required value={form.name} onChange={(event) => setForm({ ...form, name: event.target.value })} />
        </FormField>
        <FormField label="Muscle group">
          <select className="field" value={form.muscleGroup} onChange={(event) => setForm({ ...form, muscleGroup: event.target.value })}>
            {muscleGroups.map((group) => (
              <option key={group} value={group}>
                {group}
              </option>
            ))}
          </select>
        </FormField>
        <div className="grid gap-4 sm:grid-cols-2">
          <FormField label="Type">
            <select className="field" value={form.exerciseType} onChange={(event) => setForm({ ...form, exerciseType: event.target.value })}>
              {exerciseTypes.map((type) => (
                <option key={type} value={type}>
                  {type}
                </option>
              ))}
            </select>
          </FormField>
          <FormField label="Difficulty">
            <select className="field" value={form.difficulty} onChange={(event) => setForm({ ...form, difficulty: event.target.value })}>
              {difficulties.map((level) => (
                <option key={level} value={level}>
                  {level}
                </option>
              ))}
            </select>
          </FormField>
        </div>
        <FormField label="Equipment">
          <input className="field" value={form.equipment ?? ""} onChange={(event) => setForm({ ...form, equipment: event.target.value })} />
        </FormField>
        <FormField label="Description">
          <textarea className="field min-h-24" value={form.description ?? ""} onChange={(event) => setForm({ ...form, description: event.target.value })} />
        </FormField>
        <FormField label="Instructions">
          <textarea className="field min-h-28" value={form.instructions ?? ""} onChange={(event) => setForm({ ...form, instructions: event.target.value })} />
        </FormField>
        {error ? (
          <p className="text-sm text-red-300" role="alert">
            {error}
          </p>
        ) : null}
        <FormActions cancel={onCancel} pending={pending} submitLabel={editing ? "Save changes" : "Create exercise"} />
      </form>
    </FormDialog>
  );
}
