import { checkMilestone, materials, production, validateProject } from './model/analysis';
import type { Issue, MaterialResult, MilestoneResult, ProductionResult, RecipeChoices } from './model/analysis';
import type { Project } from './model/schema';

export type AnalysisRequest =
  | { type: 'validate'; project: Project }
  | { type: 'milestone'; project: Project; id: string; completed: string[] }
  | { type: 'materials'; project: Project; itemId: string; amount: number; choices: RecipeChoices }
  | { type: 'production'; project: Project; itemId: string; amount: number; choices: RecipeChoices; utilization: number; capacities: Record<string, number> };
export type AnalysisResponse =
  | { type: 'validate'; issues: Issue[] }
  | { type: 'milestone'; result: MilestoneResult }
  | { type: 'materials'; result: MaterialResult }
  | { type: 'production'; result: ProductionResult }
  | { type: 'error'; message: string };

self.onmessage = (event: MessageEvent<AnalysisRequest>) => {
  const request = event.data;
  let response: AnalysisResponse;
  try {
    switch (request.type) {
      case 'validate': response = { type: 'validate', issues: validateProject(request.project) }; break;
      case 'milestone': response = { type: 'milestone', result: checkMilestone(request.project, request.id, request.completed) }; break;
      case 'materials': response = { type: 'materials', result: materials(request.project, request.itemId, request.amount, request.choices) }; break;
      case 'production': response = { type: 'production', result: production(request.project, request.itemId, request.amount, request.utilization, request.choices, request.capacities) }; break;
    }
  } catch (error) {
    response = { type: 'error', message: error instanceof Error ? error.message : String(error) };
  }
  self.postMessage(response);
};
