import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useRef } from "react";

/**
 * Sends a change, and then reads everything again. When a failed attempt is sent again unchanged it keeps its id,
 * so nothing happens twice when only the answer got lost.
 */
export function useRequest<T, R>(change: (id: string, input: T) => Promise<R>) {
  const queryClient = useQueryClient();
  const attempt = useRef<{ id: string; content: string }>(undefined);

  return useMutation({
    mutationFn: (input: T) => {
      const content = JSON.stringify(input) ?? "";
      if (attempt.current?.content !== content) {
        attempt.current = { id: crypto.randomUUID(), content };
      }

      return change(attempt.current.id, input);
    },
    onSuccess: () => {
      attempt.current = undefined;
      return queryClient.invalidateQueries();
    },
  });
}
