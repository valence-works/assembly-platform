import { MutationCache, QueryCache, QueryClient } from "@tanstack/react-query";
import { SignedOutError } from "./client";

export const organizationsKey = ["organizations"];

export function createQueryClient(): QueryClient {
  // The page asks for the key when the organizations cannot be read, so whatever finds out first asks for those.
  const askForKey = (error: Error) => {
    if (error instanceof SignedOutError) {
      void queryClient.invalidateQueries({ queryKey: organizationsKey });
    }
  };

  const queryClient = new QueryClient({
    queryCache: new QueryCache({
      onError: (error, { queryKey }) => {
        if (queryKey[0] !== organizationsKey[0]) {
          askForKey(error);
        }
      },
    }),
    mutationCache: new MutationCache({ onError: askForKey }),
    defaultOptions: {
      queries: { retry: (failures, error) => failures < 3 && !(error instanceof SignedOutError) },
    },
  });
  return queryClient;
}
